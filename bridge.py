#!/usr/bin/env python3
"""Minimal authenticated bridge between the DSH SDK runtime and a native client.

The bridge runs on the modern Windows host that has DeepSeek Harness installed.
It starts ``dsh --profile sdk`` as a child, performs the official SDK JSON-RPC
handshake, and exposes a small HTTP/SSE API for the Win7-compatible WinForms
client. Python 3.9+ and the standard library are sufficient.
"""
from __future__ import annotations

import argparse
import atexit
import hmac
import json
import os
from pathlib import Path
import queue
import secrets
import signal
import socket
import subprocess
import sys
import threading
import time
import uuid
from collections import deque
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from typing import Any, Deque, Dict, Iterable, List, Optional, Tuple

VERSION = "0.1.0"
DEFAULT_PORT = 8766
DEFAULT_HOST = "127.0.0.1"
MAX_BODY_BYTES = 128 * 1024
MAX_MESSAGE_CHARS = 16000
TURN_TIMEOUT_SECONDS = 15 * 60
REQUEST_TIMEOUT_SECONDS = 90
KEEPALIVE_SECONDS = 10


def app_paths() -> Tuple[Path, Path]:
    """Resolve the installed DSH Desktop executable and embedded CLI entry."""
    app = Path(
        os.environ.get("DSH_NATIVE_APP")
        or os.environ.get("TWINRELAY_DSH_HOME")
        or Path(os.environ.get("LOCALAPPDATA", "")) / "Programs" / "DeepSeek Harness"
    )
    executable = Path(os.environ.get("DSH_NATIVE_EXE") or app / "DeepSeek Harness.exe")
    cli = Path(
        os.environ.get("DSH_NATIVE_CLI")
        or app
        / "resources/app.asar/dsh/node_modules/@deepseek-ai/dsh-desktop-host/lib/cli.js"
    )
    return executable, cli


def load_or_create_token(path: Optional[str]) -> Tuple[str, bool]:
    """Return (token, created). The default token file is private to the user."""
    if not path:
        base = Path(os.environ.get("LOCALAPPDATA") or Path.home() / "AppData/Local")
        path = str(base / "DshNativeBridge" / "token")
    token_path = Path(path)
    try:
        existing = token_path.read_text(encoding="utf-8").strip()
        if len(existing) >= 24:
            return existing, False
    except OSError:
        pass
    token = secrets.token_urlsafe(32)
    try:
        token_path.parent.mkdir(parents=True, exist_ok=True)
        token_path.write_text(token + "\n", encoding="utf-8")
        try:
            os.chmod(token_path, 0o600)
        except OSError:
            pass
    except OSError as error:
        print(
            "[bridge] warning: could not save token to %s (%s); using an ephemeral token"
            % (token_path, error),
            file=sys.stderr,
        )
    return token, True


class SdkRuntime:
    """One persistent ``dsh --profile sdk`` process with a tiny JSON-RPC client."""

    def __init__(
        self,
        executable: Path,
        cli: Path,
        cwd: str,
        provider: str,
        model: str,
        reasoning_effort: Optional[str],
        *,
        profile: str = "sdk",
        verbose: bool = False,
    ) -> None:
        self.executable = executable
        self.cli = cli
        self.cwd = cwd
        self.provider = provider
        self.model = model
        self.reasoning_effort = reasoning_effort
        self.profile = profile
        self.verbose = verbose
        self.process: Optional[subprocess.Popen[str]] = None
        self.inbox: "queue.Queue[Dict[str, Any]]" = queue.Queue()
        self.pending: Deque[Dict[str, Any]] = deque()
        self.stderr_tail: Deque[str] = deque(maxlen=30)
        self.next_id = 0
        self.request_lock = threading.Lock()
        self.server_info: Dict[str, Any] = {}

    def log(self, message: str) -> None:
        if self.verbose:
            print("[sdk] " + message, file=sys.stderr, flush=True)

    def start(self) -> None:
        if not self.executable.is_file():
            raise RuntimeError(
                "DeepSeek Harness Desktop was not found. Set DSH_NATIVE_APP or "
                "TWINRELAY_DSH_HOME to its installation directory."
            )
        env = os.environ.copy()
        for key in (
            "DSH_PROFILE",
            "DSH_PROFILE_DIR",
            "DSH_WEB_URL",
            "DSH_SESSION_ID",
            "DSH_SHELL",
            "DSH_CODEX_DELEGATED",
        ):
            env.pop(key, None)
        env["ELECTRON_RUN_AS_NODE"] = "1"
        command = [
            str(self.executable),
            "--expose-internals",
            str(self.cli),
            "--profile",
            self.profile,
        ]
        try:
            self.process = subprocess.Popen(
                command,
                stdin=subprocess.PIPE,
                stdout=subprocess.PIPE,
                stderr=subprocess.PIPE,
                text=True,
                encoding="utf-8",
                errors="replace",
                cwd=self.cwd,
                env=env,
                bufsize=1,
            )
        except OSError as error:
            raise RuntimeError("Could not start the DSH SDK runtime: %s" % error) from error
        threading.Thread(target=self._read_stdout, daemon=True, name="dsh-sdk-stdout").start()
        threading.Thread(target=self._read_stderr, daemon=True, name="dsh-sdk-stderr").start()

        params: Dict[str, Any] = {
            "cwd": self.cwd,
            "provider": self.provider,
            "model": self.model,
        }
        if self.reasoning_effort:
            params["reasoningEffort"] = self.reasoning_effort
        result = self.request("initialize", params, timeout=REQUEST_TIMEOUT_SECONDS)
        self.server_info = result.get("serverInfo") or {}
        self.log("initialized %s" % json.dumps(self.server_info, ensure_ascii=False))

    def _read_stdout(self) -> None:
        assert self.process is not None and self.process.stdout is not None
        for line in self.process.stdout:
            line = line.strip()
            if not line:
                continue
            try:
                message = json.loads(line)
            except ValueError:
                continue
            if isinstance(message, dict):
                self.inbox.put(message)
        self.inbox.put({"__eof__": True})

    def _read_stderr(self) -> None:
        assert self.process is not None and self.process.stderr is not None
        for line in self.process.stderr:
            stripped = line.rstrip()
            self.stderr_tail.append(stripped)
            if self.verbose:
                print("[sdk:stderr] " + stripped, file=sys.stderr, flush=True)

    def is_alive(self) -> bool:
        return self.process is not None and self.process.poll() is None

    def _write(self, message: Dict[str, Any]) -> None:
        if not self.is_alive() or self.process is None or self.process.stdin is None:
            raise RuntimeError("The DSH SDK runtime is not running.")
        try:
            self.process.stdin.write(json.dumps(message, ensure_ascii=False) + "\n")
            self.process.stdin.flush()
        except (OSError, ValueError) as error:
            raise RuntimeError("Could not write to the DSH SDK runtime: %s" % error) from error

    def next_message(self, timeout: float) -> Dict[str, Any]:
        """Return the next queued protocol message, preserving early notifications."""
        if self.pending:
            return self.pending.popleft()
        try:
            message = self.inbox.get(timeout=max(0.01, timeout))
        except queue.Empty as error:
            raise TimeoutError("Timed out waiting for the DSH SDK runtime.") from error
        if message.get("__eof__"):
            raise RuntimeError("The DSH SDK runtime exited.")
        return message

    def request(self, method: str, params: Dict[str, Any], timeout: float) -> Dict[str, Any]:
        """Send one request and buffer notifications that arrive before its reply."""
        with self.request_lock:
            self.next_id += 1
            request_id = self.next_id
            early: List[Dict[str, Any]] = list(self.pending)
            self.pending.clear()
            self._write({"jsonrpc": "2.0", "id": request_id, "method": method, "params": params})
            deadline = time.monotonic() + timeout
            while True:
                remaining = deadline - time.monotonic()
                if remaining <= 0:
                    raise TimeoutError("The DSH SDK did not answer %s in time." % method)
                message = self.next_message(remaining)
                if "method" in message:
                    if message.get("id") is None:
                        early.append(message)
                    else:
                        # Server-initiated approvals/questions are intentionally not enabled
                        # by this proof of concept; keep them out of early notifications.
                        self.log("ignored server request %s" % message.get("method"))
                    continue
                if message.get("id") != request_id:
                    continue
                self.pending.extend(early)
                if "error" in message:
                    error = message.get("error") or {}
                    detail = error.get("message") if isinstance(error, dict) else str(error)
                    raise RuntimeError("DSH SDK error: %s" % (detail or "unknown error"))
                result = message.get("result")
                return result if isinstance(result, dict) else {}

    def discard_pending(self) -> None:
        self.pending.clear()

    def prompt(self, session_id: str, text: str) -> Dict[str, Any]:
        self.discard_pending()
        return self.request(
            "session/prompt",
            {
                "sessionId": session_id,
                "contentBlocks": [{"type": "text", "text": text}],
                "timeZone": "Asia/Shanghai",
            },
            timeout=REQUEST_TIMEOUT_SECONDS,
        )

    def diagnostic(self) -> str:
        if self.stop_reason:
            return self.stop_reason
        return "\n".join(list(self.stderr_tail)[-8:])

    stop_reason = ""

    def close(self) -> None:
        process = self.process
        if process is None:
            return
        self.process = None
        try:
            if process.poll() is None and process.stdin is not None:
                try:
                    process.stdin.write(
                        json.dumps({"jsonrpc": "2.0", "id": 999999, "method": "shutdown"}) + "\n"
                    )
                    process.stdin.flush()
                except (OSError, ValueError):
                    pass
                try:
                    process.wait(timeout=8)
                except subprocess.TimeoutExpired:
                    process.terminate()
                    try:
                        process.wait(timeout=3)
                    except subprocess.TimeoutExpired:
                        process.kill()
        finally:
            for stream in (process.stdin, process.stdout, process.stderr):
                try:
                    if stream is not None:
                        stream.close()
                except OSError:
                    pass


def assistant_text(event: Dict[str, Any]) -> str:
    """Extract visible assistant text from an assistant/message session event."""
    data = event.get("data") or {}
    message = data.get("message") or {}
    blocks = message.get("content") or []
    parts: List[str] = []
    for block in blocks:
        if isinstance(block, dict) and block.get("type") == "text":
            value = block.get("text")
            if isinstance(value, str):
                parts.append(value)
    return "".join(parts)


def activity_for(event: Dict[str, Any]) -> Optional[Dict[str, Any]]:
    """Convert tool-facing durable session events into a small UI status line."""
    kind = event.get("type")
    if not isinstance(kind, str):
        return None
    if kind == "tool/call":
        data = event.get("data") or {}
        call = data.get("call") if isinstance(data.get("call"), dict) else data
        name = call.get("name") if isinstance(call, dict) else None
        return {"type": kind, "name": name if isinstance(name, str) else ""}
    if kind in ("tool/result", "step/start", "step/end", "turn/end"):
        return {"type": kind}
    return None


class Bridge:
    def __init__(self, runtime: SdkRuntime, token: str, cwd: str) -> None:
        self.runtime = runtime
        self.token = token
        self.cwd = cwd
        self.chat_lock = threading.Lock()
        self.server: Optional[ThreadingHTTPServer] = None

    def authorized(self, header: Optional[str]) -> bool:
        if not header:
            return False
        scheme, _, value = header.partition(" ")
        return scheme.lower() == "bearer" and hmac.compare_digest(value.strip(), self.token)


class BridgeHandler(BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"
    server_version = "DshNativeBridge/" + VERSION

    def log_message(self, fmt: str, *args: Any) -> None:
        if self.path.startswith("/v1/"):
            print("[http] " + (fmt % args), flush=True)

    @property
    def bridge(self) -> Bridge:
        return self.server.bridge  # type: ignore[attr-defined]

    def _json_response(self, status: int, payload: Dict[str, Any]) -> None:
        body = json.dumps(payload, ensure_ascii=False).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def _authorize(self) -> bool:
        if self.bridge.authorized(self.headers.get("Authorization")):
            return True
        self._json_response(401, {"error": "unauthorized"})
        return False

    def do_GET(self) -> None:  # noqa: N802 - BaseHTTPRequestHandler API
        path = self.path.split("?", 1)[0]
        if path == "/v1/health":
            if not self._authorize():
                return
            self._json_response(
                200,
                {
                    "ok": self.bridge.runtime.is_alive(),
                    "bridgeVersion": VERSION,
                    "model": self.bridge.runtime.model,
                    "provider": self.bridge.runtime.provider,
                    "cwd": self.bridge.cwd,
                    "serverInfo": self.bridge.runtime.server_info,
                },
            )
            return
        self._json_response(404, {"error": "not found"})

    def _sse(self, event: str, payload: Dict[str, Any]) -> None:
        data = json.dumps(payload, ensure_ascii=False)
        self.wfile.write(("event: %s\ndata: %s\n\n" % (event, data)).encode("utf-8"))
        self.wfile.flush()

    def _sse_comment(self, text: str) -> None:
        self.wfile.write((": %s\n\n" % text).encode("utf-8"))
        self.wfile.flush()

    def _stream_chat(self, message: str, session_id: str) -> None:
        runtime = self.bridge.runtime
        self.send_response(200)
        self.send_header("Content-Type", "text/event-stream; charset=utf-8")
        self.send_header("Cache-Control", "no-cache, no-transform")
        self.send_header("Connection", "close")
        self.send_header("X-Accel-Buffering", "no")
        self.end_headers()
        self.close_connection = True
        try:
            self._sse("session", {"sessionId": session_id})
            try:
                runtime.prompt(session_id, message)
            except Exception as error:  # noqa: BLE001 - surfaced to the client as SSE
                self._sse("error", {"message": str(error)})
                return
            deadline = time.monotonic() + TURN_TIMEOUT_SECONDS
            while True:
                remaining = deadline - time.monotonic()
                if remaining <= 0:
                    self._sse("error", {"message": "DSH turn timed out."})
                    return
                try:
                    item = runtime.next_message(min(KEEPALIVE_SECONDS, remaining))
                except TimeoutError:
                    self._sse_comment("keepalive")
                    continue
                except Exception as error:  # noqa: BLE001
                    self._sse("error", {"message": str(error)})
                    return
                method = item.get("method")
                params = item.get("params") if isinstance(item.get("params"), dict) else {}
                if method == "session.event" and params.get("sessionId") == session_id:
                    event = params.get("event") if isinstance(params.get("event"), dict) else {}
                    kind = event.get("type")
                    if kind == "assistant/message":
                        text = assistant_text(event)
                        if text:
                            self._sse("assistant", {"text": text, "seq": event.get("seq")})
                    else:
                        activity = activity_for(event)
                        if activity is not None:
                            self._sse("activity", activity)
                elif method == "session.status" and params.get("sessionId") == session_id:
                    status = params.get("status")
                    if status in ("running", "idle"):
                        self._sse("status", {"status": status})
                        if status == "idle":
                            self._sse("done", {"sessionId": session_id})
                            return
                elif "error" in item and "id" in item:
                    error = item.get("error") or {}
                    detail = error.get("message") if isinstance(error, dict) else str(error)
                    self._sse("error", {"message": "DSH SDK error: %s" % detail})
                    return
        except (BrokenPipeError, ConnectionResetError, ConnectionAbortedError):
            # The client went away. The runtime keeps the turn and drops or reuses
            # its output on the next request; this proof of concept does not cancel it.
            return
        except OSError as error:
            try:
                self._sse("error", {"message": "Connection error: %s" % error})
            except OSError:
                pass

    def do_POST(self) -> None:  # noqa: N802 - BaseHTTPRequestHandler API
        path = self.path.split("?", 1)[0]
        if path == "/v1/shutdown":
            if not self._authorize():
                return
            self._json_response(200, {"ok": True})
            threading.Thread(target=self._shutdown_server, daemon=True).start()
            return
        if path != "/v1/chat":
            self._json_response(404, {"error": "not found"})
            return
        if not self._authorize():
            return
        try:
            length = int(self.headers.get("Content-Length", "0"))
        except ValueError:
            length = 0
        if length <= 0 or length > MAX_BODY_BYTES:
            self._json_response(400, {"error": "request body is missing or too large"})
            return
        try:
            payload = json.loads(self.rfile.read(length).decode("utf-8"))
        except (ValueError, UnicodeError):
            self._json_response(400, {"error": "invalid JSON"})
            return
        if not isinstance(payload, dict):
            self._json_response(400, {"error": "JSON object expected"})
            return
        message = payload.get("message")
        session_id = payload.get("session_id")
        if not isinstance(message, str) or not message.strip():
            self._json_response(400, {"error": "message must be a nonempty string"})
            return
        if len(message) > MAX_MESSAGE_CHARS:
            self._json_response(400, {"error": "message exceeds %d characters" % MAX_MESSAGE_CHARS})
            return
        if session_id is not None and not isinstance(session_id, str):
            self._json_response(400, {"error": "session_id must be a string"})
            return
        try:
            if session_id:
                uuid.UUID(session_id)
            else:
                session_id = str(uuid.uuid4())
        except ValueError:
            self._json_response(400, {"error": "session_id must be a UUID"})
            return
        if not self.bridge.runtime.is_alive():
            self._json_response(503, {"error": "the DSH SDK runtime is not running"})
            return
        if not self.bridge.chat_lock.acquire(blocking=False):
            self._json_response(409, {"error": "another chat request is already running"})
            return
        try:
            self._stream_chat(message.strip(), session_id)
        finally:
            self.bridge.chat_lock.release()

    def _shutdown_server(self) -> None:
        time.sleep(0.15)
        try:
            self.bridge.runtime.close()
        finally:
            server = self.bridge.server
            if server is not None:
                server.shutdown()


def main(argv: Optional[Iterable[str]] = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--host", default=DEFAULT_HOST, help="listen address; keep 127.0.0.1 unless using a VPN/proxy")
    parser.add_argument("--port", type=int, default=DEFAULT_PORT)
    parser.add_argument("--token", help="shared token; prefer --token-file or the default file")
    parser.add_argument("--token-file", help="file holding the shared token")
    parser.add_argument("--cwd", default=os.getcwd(), help="working directory recorded on SDK sessions")
    parser.add_argument("--provider", default=os.environ.get("DSH_NATIVE_PROVIDER", "deepseek-account"))
    parser.add_argument("--model", default=os.environ.get("DSH_NATIVE_MODEL", "deepseek-flash"))
    parser.add_argument("--reasoning-effort", default=os.environ.get("DSH_NATIVE_REASONING_EFFORT", "low"))
    parser.add_argument("--verbose", action="store_true")
    args = parser.parse_args(list(argv) if argv is not None else None)

    executable, cli = app_paths()
    cwd = str(Path(args.cwd).resolve())
    if args.token:
        token, created = args.token, False
    else:
        token, created = load_or_create_token(args.token_file)
    runtime = SdkRuntime(
        executable,
        cli,
        cwd,
        args.provider,
        args.model,
        args.reasoning_effort,
        verbose=args.verbose,
    )
    try:
        runtime.start()
    except Exception as error:  # noqa: BLE001 - startup diagnostics belong on stderr
        print("DshNativeBridge failed to start: %s" % error, file=sys.stderr)
        detail = runtime.stderr_tail
        if detail:
            print("\n".join(detail), file=sys.stderr)
        runtime.close()
        return 1

    server = ThreadingHTTPServer((args.host, args.port), BridgeHandler)
    server.daemon_threads = True
    bridge = Bridge(runtime, token, cwd)
    bridge.server = server
    server.bridge = bridge  # type: ignore[attr-defined]
    atexit.register(runtime.close)
    try:
        print("DSH Native Bridge %s listening on http://%s:%d" % (VERSION, args.host, args.port), flush=True)
        print("Model: %s / %s" % (args.provider, args.model), flush=True)
        if not args.token:
            print("Token file: %s%s" % (args.token_file or "<default>", " (new token created)" if created else ""), flush=True)
            if created:
                print("Token: %s" % token, flush=True)
        else:
            print("Token: provided on the command line", flush=True)
        if args.host not in ("127.0.0.1", "localhost", "::1"):
            print("WARNING: the bridge is listening beyond loopback. Use a VPN or TLS proxy; do not expose it directly.", flush=True)
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        try:
            server.server_close()
        finally:
            bridge.runtime.close()
    return 0


if __name__ == "__main__":
    sys.exit(main())
