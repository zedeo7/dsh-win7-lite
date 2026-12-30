using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace DshNativeClient
{
    internal static class Theme
    {
        public static readonly Color Canvas = Color.FromArgb(244, 247, 251);
        public static readonly Color White = Color.White;
        public static readonly Color Ink = Color.FromArgb(23, 43, 77);
        public static readonly Color Muted = Color.FromArgb(100, 116, 139);
        public static readonly Color Subtle = Color.FromArgb(148, 163, 184);
        public static readonly Color Border = Color.FromArgb(226, 232, 240);
        public static readonly Color Field = Color.FromArgb(248, 250, 252);
        public static readonly Color Accent = Color.FromArgb(15, 118, 110);
        public static readonly Color AccentDark = Color.FromArgb(12, 92, 86);
        public static readonly Color AccentBlue = Color.FromArgb(37, 99, 235);
        public static readonly Color AccentSoft = Color.FromArgb(230, 247, 245);
        public static readonly Color AccentSoftHover = Color.FromArgb(204, 243, 238);
        public static readonly Color UserFill = Color.FromArgb(224, 242, 254);
        public static readonly Color UserBorder = Color.FromArgb(186, 230, 253);
        public static readonly Color UserTitle = Color.FromArgb(7, 89, 133);
        public static readonly Color Error = Color.FromArgb(185, 28, 28);
        public static readonly Color ErrorDark = Color.FromArgb(127, 29, 29);
        public static readonly Color ErrorFill = Color.FromArgb(254, 242, 242);
        public static readonly Color ErrorBorder = Color.FromArgb(254, 202, 202);
        public static readonly Color InfoFill = Color.FromArgb(241, 245, 249);
        public static readonly Color Success = Color.FromArgb(22, 163, 74);
        public static readonly Color Warning = Color.FromArgb(217, 119, 6);
        public static readonly Color Idle = Color.FromArgb(148, 163, 184);
    }

    internal static class Ui
    {
        public static GraphicsPath RoundedPath(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            int diameter = radius * 2;
            if (diameter > bounds.Width) diameter = bounds.Width;
            if (diameter > bounds.Height) diameter = bounds.Height;
            if (diameter <= 1)
            {
                path.AddRectangle(bounds);
                return path;
            }
            Rectangle arc = new Rectangle(bounds.Location, new Size(diameter, diameter));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static string Clock(string prefix)
        {
            return prefix + "  ·  " + DateTime.Now.ToString("HH:mm");
        }

        public static Color Blend(Color a, Color b, float amount)
        {
            amount = Math.Max(0F, Math.Min(1F, amount));
            int r = (int)(a.R + (b.R - a.R) * amount);
            int g = (int)(a.G + (b.G - a.G) * amount);
            int bl = (int)(a.B + (b.B - a.B) * amount);
            return Color.FromArgb(r, g, bl);
        }
    }

    internal enum ButtonKind
    {
        Primary,
        Secondary,
        Soft,
        Ghost
    }

    internal sealed class RoundedButton : Button
    {
        private ButtonKind _kind;
        private int _cornerRadius;
        private bool _hovered;
        private bool _pressed;

        public RoundedButton()
        {
            _kind = ButtonKind.Primary;
            _cornerRadius = 11;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            Height = 36;
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        public ButtonKind Kind
        {
            get { return _kind; }
            set { _kind = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) _pressed = true;
            Invalidate();
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // Everything is painted in OnPaint to keep rounded edges flicker-free.
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            Color fill;
            Color border;
            Color text;
            if (!Enabled)
            {
                fill = Kind == ButtonKind.Primary || Kind == ButtonKind.Soft ? Color.FromArgb(226, 232, 240) : BackColor;
                border = Theme.Border;
                text = Theme.Subtle;
            }
            else
            {
                switch (Kind)
                {
                    case ButtonKind.Secondary:
                        fill = _pressed ? Color.FromArgb(226, 232, 240) : (_hovered ? Color.FromArgb(241, 245, 249) : Theme.White);
                        border = Theme.Border;
                        text = Theme.Ink;
                        break;
                    case ButtonKind.Soft:
                        fill = _pressed ? Color.FromArgb(167, 243, 208) : (_hovered ? Theme.AccentSoftHover : Theme.AccentSoft);
                        border = Color.Empty;
                        text = Theme.AccentDark;
                        break;
                    case ButtonKind.Ghost:
                        fill = _pressed ? Color.FromArgb(226, 232, 240) : (_hovered ? Color.FromArgb(241, 245, 249) : BackColor);
                        border = Color.Empty;
                        text = Theme.Accent;
                        break;
                    default:
                        fill = _pressed ? Theme.AccentDark : (_hovered ? Color.FromArgb(13, 108, 102) : Theme.Accent);
                        border = Color.Empty;
                        text = Theme.White;
                        break;
                }
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundedPath(rect, _cornerRadius))
            using (SolidBrush brush = new SolidBrush(fill))
            {
                g.FillPath(brush, path);
                if (!border.IsEmpty)
                {
                    using (Pen pen = new Pen(border, 1F))
                    {
                        g.DrawPath(pen, path);
                    }
                }
            }

            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                format.Trimming = StringTrimming.EllipsisCharacter;
                using (SolidBrush textBrush = new SolidBrush(text))
                {
                    g.DrawString(Text, Font, textBrush, new RectangleF(4, 0, Width - 8, Height), format);
                }
            }

            if (Focused && ShowFocusCues)
            {
                Rectangle focusRect = new Rectangle(4, 4, Math.Max(0, Width - 9), Math.Max(0, Height - 9));
                ControlPaint.DrawFocusRectangle(g, focusRect);
            }
        }
    }

    internal sealed class CardPanel : Panel
    {
        private Color _fillColor;
        private Color _borderColor;
        private int _cornerRadius;
        private int _borderWidth;

        public CardPanel()
        {
            _fillColor = Theme.White;
            _borderColor = Theme.Border;
            _cornerRadius = 16;
            _borderWidth = 1;
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        public Color FillColor
        {
            get { return _fillColor; }
            set { _fillColor = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public int BorderWidth
        {
            get { return _borderWidth; }
            set { _borderWidth = value; Invalidate(); }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = Ui.RoundedPath(rect, _cornerRadius))
            {
                using (SolidBrush fill = new SolidBrush(_fillColor))
                {
                    g.FillPath(fill, path);
                }
                if (_borderWidth > 0)
                {
                    using (Pen border = new Pen(_borderColor, _borderWidth))
                    {
                        g.DrawPath(border, path);
                    }
                }
            }
            base.OnPaint(e);
        }
    }

    internal sealed class BrandMark : Control
    {
        public BrandMark()
        {
            BackColor = Theme.White;
            Size = new Size(38, 38);
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            Rectangle rect = new Rectangle(1, 1, Width - 3, Height - 3);
            using (GraphicsPath path = Ui.RoundedPath(rect, Math.Max(8, Height / 4)))
            using (LinearGradientBrush brush = new LinearGradientBrush(rect, Theme.Accent, Theme.AccentBlue, 45F))
            {
                g.FillPath(brush, path);
            }
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Center;
                format.LineAlignment = StringAlignment.Center;
                using (Font font = new Font(Font.FontFamily, Height * 0.34F, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush text = new SolidBrush(Color.White))
                {
                    g.DrawString("D", font, text, new RectangleF(0, -1, Width, Height), format);
                }
            }
        }
    }

    internal sealed class StatusDot : Control
    {
        private Color _dotColor;

        public StatusDot()
        {
            _dotColor = Theme.Idle;
            Size = new Size(14, 14);
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        public void SetState(Color color)
        {
            _dotColor = color;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);
            int d = Math.Min(Width, Height);
            using (SolidBrush glow = new SolidBrush(Color.FromArgb(52, _dotColor)))
            {
                g.FillEllipse(glow, 0, 0, d - 1, d - 1);
            }
            using (SolidBrush dot = new SolidBrush(_dotColor))
            {
                g.FillEllipse(dot, d * 0.27F, d * 0.27F, d * 0.46F, d * 0.46F);
            }
        }
    }

    internal enum BubbleKind
    {
        User,
        Assistant,
        Error,
        Info
    }

    internal sealed class BubbleView : Control
    {
        private const int PadX = 16;
        private const int PadTop = 11;
        private const int PadBottom = 12;
        private const int TitleGap = 4;
        private readonly BubbleKind _kind;
        private readonly Font _titleFont;
        private readonly Font _bodyFont;
        private readonly string _title;
        private readonly string _body;
        private const TextFormatFlags TitleFlags =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
        private const TextFormatFlags BodyFlags =
            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;

        public BubbleView(BubbleKind kind, string title, string body, Font titleFont, Font bodyFont)
        {
            _kind = kind;
            _title = title ?? "";
            _body = body ?? "";
            _titleFont = titleFont;
            _bodyFont = bodyFont;
            TabStop = false;
            BackColor = Theme.Canvas;
            AccessibleName = _title;
            AccessibleDescription = _body;
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("复制这条消息", null, delegate { CopyBody(); });
            ContextMenuStrip = menu;
        }

        public BubbleKind Kind
        {
            get { return _kind; }
        }

        public string Title
        {
            get { return _title; }
        }

        public string Body
        {
            get { return _body; }
        }

        public int CalculateHeight(int width)
        {
            int contentWidth = Math.Max(40, width - PadX * 2);
            int titleHeight = TextRenderer.MeasureText(
                _title, _titleFont, new Size(contentWidth, 1000), TitleFlags).Height;
            int bodyHeight = TextRenderer.MeasureText(
                _body.Length == 0 ? " " : _body,
                _bodyFont,
                new Size(contentWidth, 100000),
                BodyFlags).Height;
            return PadTop + titleHeight + TitleGap + bodyHeight + PadBottom;
        }

        private void CopyBody()
        {
            try
            {
                Clipboard.SetText(_body);
            }
            catch
            {
                // Clipboard may be temporarily locked by another application.
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            Color fill;
            Color border;
            Color titleColor;
            Color bodyColor;
            switch (_kind)
            {
                case BubbleKind.User:
                    fill = Theme.UserFill;
                    border = Theme.UserBorder;
                    titleColor = Theme.UserTitle;
                    bodyColor = Theme.Ink;
                    break;
                case BubbleKind.Error:
                    fill = Theme.ErrorFill;
                    border = Theme.ErrorBorder;
                    titleColor = Theme.Error;
                    bodyColor = Theme.ErrorDark;
                    break;
                case BubbleKind.Info:
                    fill = Theme.InfoFill;
                    border = Theme.Border;
                    titleColor = Theme.Muted;
                    bodyColor = Color.FromArgb(71, 85, 105);
                    break;
                default:
                    fill = Theme.White;
                    border = Theme.Border;
                    titleColor = Theme.Accent;
                    bodyColor = Theme.Ink;
                    break;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 2);
            using (GraphicsPath path = Ui.RoundedPath(rect, 14))
            {
                using (SolidBrush fillBrush = new SolidBrush(fill))
                {
                    g.FillPath(fillBrush, path);
                }
                using (Pen borderPen = new Pen(border, 1F))
                {
                    g.DrawPath(borderPen, path);
                }
            }

            int contentWidth = Math.Max(40, Width - PadX * 2);
            int titleHeight = TextRenderer.MeasureText(
                _title, _titleFont, new Size(contentWidth, 1000), TitleFlags).Height;
            Rectangle titleRect = new Rectangle(PadX, PadTop, contentWidth, titleHeight);
            TextRenderer.DrawText(g, _title, _titleFont, titleRect, titleColor, TitleFlags | TextFormatFlags.VerticalCenter);

            int bodyTop = PadTop + titleHeight + TitleGap;
            Rectangle bodyRect = new Rectangle(PadX, bodyTop, contentWidth, Math.Max(1, Height - bodyTop - PadBottom));
            TextRenderer.DrawText(g, _body, _bodyFont, bodyRect, bodyColor, BodyFlags);
        }
    }

    internal sealed class ChatView : UserControl
    {
        private readonly FlowLayoutPanel _flow;
        private readonly List<BubbleView> _bubbles;
        private readonly Panel _emptyState;
        private readonly Font _titleFont;
        private readonly Font _bodyFont;
        private Font _emptyTitleFont;
        private Font _emptySubtitleFont;
        private Font _emptyStepFont;
        private bool _layingOut;

        public ChatView()
        {
            BackColor = Theme.Canvas;
            Font = new Font("Microsoft YaHei", 10F, FontStyle.Regular);
            DoubleBuffered = true;
            _bubbles = new List<BubbleView>();
            _titleFont = new Font(Font.FontFamily, 8.25F, FontStyle.Bold);
            _bodyFont = new Font(Font.FontFamily, 10F, FontStyle.Regular);

            _flow = new FlowLayoutPanel();
            _flow.Dock = DockStyle.Fill;
            _flow.FlowDirection = FlowDirection.TopDown;
            _flow.WrapContents = false;
            _flow.AutoScroll = true;
            _flow.BackColor = Theme.Canvas;
            _flow.Padding = new Padding(16, 14, 16, 14);
            _flow.Resize += delegate { LayoutMessages(false); };
            Controls.Add(_flow);

            _emptyState = BuildEmptyState();
            Controls.Add(_emptyState);
            _emptyState.BringToFront();
        }

        public int MessageCount
        {
            get { return _bubbles.Count; }
        }

        private Panel BuildEmptyState()
        {
            Panel outer = new Panel();
            outer.Dock = DockStyle.Fill;
            outer.BackColor = Theme.Canvas;

            _emptyTitleFont = new Font(Font.FontFamily, 16F, FontStyle.Bold);
            _emptySubtitleFont = new Font(Font.FontFamily, 9.25F, FontStyle.Regular);
            _emptyStepFont = new Font(Font.FontFamily, 8.25F, FontStyle.Regular);

            TableLayoutPanel center = new TableLayoutPanel();
            center.Dock = DockStyle.Fill;
            center.BackColor = Theme.Canvas;
            center.ColumnCount = 1;
            center.RowCount = 5;
            center.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            center.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
            center.RowStyles.Add(new RowStyle(SizeType.Absolute, 66F));
            center.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            center.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            center.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            BrandMark mark = new BrandMark();
            mark.Size = new Size(56, 56);
            mark.BackColor = Theme.Canvas;
            mark.Anchor = AnchorStyles.None;
            mark.Margin = new Padding(0, 4, 0, 6);
            center.Controls.Add(mark, 0, 1);

            Label title = new Label();
            title.AutoSize = true;
            title.Anchor = AnchorStyles.None;
            title.Text = "准备好，开始对话";
            title.Font = _emptyTitleFont;
            title.ForeColor = Theme.Ink;
            title.BackColor = Theme.Canvas;
            title.Margin = new Padding(0, 10, 0, 6);
            center.Controls.Add(title, 0, 2);

            Label subtitle = new Label();
            subtitle.AutoSize = true;
            subtitle.Anchor = AnchorStyles.None;
            subtitle.MaximumSize = new Size(560, 0);
            subtitle.TextAlign = ContentAlignment.MiddleCenter;
            subtitle.Text = "先在左侧填写 Pinggy HTTPS 地址和访问令牌。\n连接成功、发送消息后，对话会显示在这里。";
            subtitle.Font = _emptySubtitleFont;
            subtitle.ForeColor = Theme.Muted;
            subtitle.BackColor = Theme.Canvas;
            subtitle.Margin = new Padding(0, 0, 0, 16);
            center.Controls.Add(subtitle, 0, 3);

            Label steps = new Label();
            steps.AutoSize = true;
            steps.Anchor = AnchorStyles.None;
            steps.MaximumSize = new Size(600, 0);
            steps.TextAlign = ContentAlignment.MiddleCenter;
            steps.Text = "地址更新时：粘贴新 URL  →  测试连接  →  继续对话";
            steps.Font = _emptyStepFont;
            steps.ForeColor = Theme.Accent;
            steps.BackColor = Theme.Canvas;
            steps.Margin = new Padding(0, 0, 0, 4);
            center.Controls.Add(steps, 0, 4);

            outer.Controls.Add(center);
            return outer;
        }

        public void AddMessage(BubbleKind kind, string title, string body)
        {
            if (_emptyState.Visible) _emptyState.Visible = false;
            BubbleView bubble = new BubbleView(kind, title, body ?? "", _titleFont, _bodyFont);
            _bubbles.Add(bubble);
            _flow.Controls.Add(bubble);
            LayoutMessages(true);
        }

        public void ClearMessages()
        {
            _flow.SuspendLayout();
            foreach (BubbleView bubble in _bubbles)
            {
                _flow.Controls.Remove(bubble);
                bubble.Dispose();
            }
            _bubbles.Clear();
            _flow.AutoScrollPosition = Point.Empty;
            _flow.ResumeLayout(true);
            _emptyState.Visible = true;
            _emptyState.BringToFront();
        }

        public string GetTranscriptText()
        {
            StringBuilder builder = new StringBuilder();
            foreach (BubbleView bubble in _bubbles)
            {
                if (builder.Length > 0) builder.AppendLine().AppendLine();
                builder.AppendLine(bubble.Title);
                builder.Append(bubble.Body);
            }
            return builder.ToString();
        }

        private void LayoutMessages(bool scrollToEnd)
        {
            if (_layingOut || _bubbles.Count == 0 || _flow.ClientSize.Width <= 0) return;
            _layingOut = true;
            _flow.SuspendLayout();
            try
            {
                int available = _flow.ClientSize.Width - _flow.Padding.Horizontal -
                    SystemInformation.VerticalScrollBarWidth - 4;
                if (available < 220) available = 220;
                int bubbleWidth = (int)(available * 0.78);
                if (bubbleWidth > 670) bubbleWidth = 670;
                if (bubbleWidth < 250) bubbleWidth = Math.Min(available, 250);

                foreach (BubbleView bubble in _bubbles)
                {
                    bubble.Width = bubbleWidth;
                    bubble.Height = Math.Max(48, bubble.CalculateHeight(bubbleWidth));
                    int left = bubble.Kind == BubbleKind.User ? Math.Max(0, available - bubbleWidth) : 0;
                    bubble.Margin = new Padding(left, 0, 0, 10);
                }
            }
            finally
            {
                _flow.ResumeLayout(true);
                _layingOut = false;
            }

            if (scrollToEnd && IsHandleCreated)
            {
                BeginInvoke(new Action(delegate { ScrollToBottom(); }));
            }
        }

        private void ScrollToBottom()
        {
            if (IsDisposed || _flow.IsDisposed) return;
            _flow.PerformLayout();
            if (_flow.VerticalScroll.Maximum > 0)
            {
                _flow.AutoScrollPosition = new Point(0, _flow.VerticalScroll.Maximum);
            }
        }
    }

    internal static class NativeText
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        public static void SetCueBanner(TextBox box, string text)
        {
            if (box == null) return;
            if (!box.IsHandleCreated)
            {
                box.HandleCreated += delegate { SetCueBanner(box, text); };
                return;
            }
            try
            {
                SendMessage(box.Handle, 0x1501, new IntPtr(1), text ?? "");
            }
            catch
            {
                // The hint is an optional nicety; older controls can simply omit it.
            }
        }
    }
}
