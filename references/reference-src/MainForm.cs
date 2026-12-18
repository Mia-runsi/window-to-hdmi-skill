using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowRelay
{
    public class MainForm : Form
    {
        // ---------- 调色板 ----------
        private static readonly Color ColBg = Color.FromArgb(244, 246, 250);
        private static readonly Color ColCard = Color.White;
        private static readonly Color ColCardSel = Color.FromArgb(246, 250, 255);
        private static readonly Color ColBorder = Color.FromArgb(226, 231, 239);
        private static readonly Color ColBorderHover = Color.FromArgb(180, 195, 216);
        private static readonly Color ColAccent = Color.FromArgb(41, 107, 255);
        private static readonly Color ColAccentHover = Color.FromArgb(30, 92, 235);
        private static readonly Color ColAccentDown = Color.FromArgb(24, 80, 212);
        private static readonly Color ColText = Color.FromArgb(25, 30, 40);
        private static readonly Color ColText2 = Color.FromArgb(102, 112, 128);
        private static readonly Color ColMuted = Color.FromArgb(150, 160, 175);
        private static readonly Color ColWarn = Color.FromArgb(205, 118, 16);
        private static readonly Color ColPreviewBg = Color.FromArgb(237, 241, 246);

        private const int HOTKEY_SHOW = 0x4A01;
        private const int HOTKEY_STOP = 0x4A02;

        private class Card
        {
            public IntPtr Hwnd;
            public string Title = "";
            public string AppName = "";
            public string ExePath = "";
            public uint Pid;
            public bool Minimized;
            public Bitmap Icon;

            public IntPtr Thumb;
            public bool ThumbRegistered;
            public bool ThumbVisible;
            public bool ThumbFailed;
            public bool HasPreview;

            public int SrcW;
            public int SrcH;
            public Rectangle Rect;
            public Rectangle PreviewRect;
        }

        // ---------- UI 控件 ----------
        private Panel header;
        private Panel footer;
        private Label lblTitle;
        private Label lblSub;
        private Label lblStatus;
        private Label lblFootHint;
        private Label lblFootVer;
        private ComboBox cboDisplay;
        private Button btnRefreshDisplay;
        private Button btnStart;
        private Button btnStop;

        private NotifyIcon tray;
        private ContextMenuStrip trayMenu;
        private Timer pollTimer;

        // ---------- 字体与缩放 ----------
        private float S = 1f;
        private Font fTitle;
        private Font fSub;
        private Font fBody;
        private Font fCardTitle;
        private Font fSmall;
        private Font fTiny;
        private Font fButton;
        private Font fEmptyTitle;

        // ---------- 布局参数（设备像素） ----------
        private int cardW;
        private int cardH;
        private int pad;
        private int prevW;
        private int prevH;
        private int stripH;
        private int gapX;
        private int gapY;
        private int titleH;
        private int cols = 1;

        // ---------- 状态 ----------
        private readonly List<DisplayInfo> displays = new List<DisplayInfo>();
        private int displayIndex = 0;
        private bool syncingCombo = false;

        private readonly List<Card> cards = new List<Card>();
        private readonly Dictionary<IntPtr, Card> cardMap = new Dictionary<IntPtr, Card>();
        private readonly HashSet<IntPtr> selected = new HashSet<IntPtr>();

        private bool projecting = false;
        private ProjectionForm projector = null;
        private string projectorDevice = "";

        private Rectangle contentRect = Rectangle.Empty;
        private int scrollOffset = 0;
        private int maxScroll = 0;
        private bool dragScroll = false;
        private int dragStartY = 0;
        private int dragStartOffset = 0;
        private Card hoverCard = null;

        private string flashMsg = null;
        private DateTime flashUntil = DateTime.MinValue;
        private bool flashShown = false;

        private bool uiReady = false;

        public MainForm()
        {
            Text = "窗口投屏";
            AutoScaleMode = AutoScaleMode.None;
            BackColor = ColBg;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            StartPosition = FormStartPosition.CenterScreen;
            MinimumSize = new Size(1040, 700);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi();
            ApplyDpi();

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            int w = Math.Min(Sc(1380), (int)(wa.Width * 0.92));
            int h = Math.Min(Sc(900), (int)(wa.Height * 0.90));
            ClientSize = new Size(w, h);
        }

        // =====================================================================
        // 基础工具
        // =====================================================================
        private int Sc(float v)
        {
            return (int)Math.Round(v * S);
        }

        private Font MakeFont(float pt, FontStyle style)
        {
            try { return new Font("Microsoft YaHei UI", pt, style, GraphicsUnit.Point); }
            catch
            {
                try { return new Font("Microsoft YaHei", pt, style, GraphicsUnit.Point); }
                catch { return new Font(SystemFonts.MessageBoxFont.FontFamily, pt, style, GraphicsUnit.Point); }
            }
        }

        private void DisposeFonts()
        {
            Font[] fs = new Font[] { fTitle, fSub, fBody, fCardTitle, fSmall, fTiny, fButton, fEmptyTitle };
            for (int i = 0; i < fs.Length; i++)
            {
                if (fs[i] != null) { try { fs[i].Dispose(); } catch { } }
            }
            fTitle = fSub = fBody = fCardTitle = fSmall = fTiny = fButton = fEmptyTitle = null;
        }

        private void ApplyDpi()
        {
            float dpi = 96f;
            try
            {
                if (IsHandleCreated) dpi = DeviceDpi;
                else using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX;
            }
            catch { dpi = 96f; }
            S = dpi / 96f;

            DisposeFonts();
            fTitle = MakeFont(15.5f, FontStyle.Bold);
            fSub = MakeFont(9.5f, FontStyle.Regular);
            fBody = MakeFont(9.5f, FontStyle.Regular);
            fCardTitle = MakeFont(9.75f, FontStyle.Bold);
            fSmall = MakeFont(8.5f, FontStyle.Regular);
            fTiny = MakeFont(7.5f, FontStyle.Bold);
            fButton = MakeFont(9.75f, FontStyle.Bold);
            fEmptyTitle = MakeFont(12f, FontStyle.Bold);

            if (lblTitle != null)
            {
                lblTitle.Font = fTitle;
                lblSub.Font = fSub;
                lblStatus.Font = fBody;
                lblFootHint.Font = fSmall;
                lblFootVer.Font = fSmall;
                cboDisplay.Font = fBody;
                btnRefreshDisplay.Font = fSmall;
                btnStart.Font = fButton;
                btnStop.Font = fButton;
                cboDisplay.ItemHeight = Sc(26);
            }
            ComputeMetrics();
        }

        private void ComputeMetrics()
        {
            cardW = Sc(296);
            pad = Sc(12);
            prevW = Sc(272);
            prevH = Sc(153);
            stripH = Sc(22);
            gapX = Sc(16);
            gapY = Sc(16);
            titleH = Sc(24);
            cardH = pad + stripH + Sc(8) + prevH + Sc(10) + titleH + pad;
        }

        private static GraphicsPath RoundRect(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            if (radius <= 0 || r.Width <= 2 || r.Height <= 2)
            {
                p.AddRectangle(r);
                return p;
            }
            int d = radius * 2;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        private static string Truncate(string s, int max)
        {
            if (s == null) return "";
            if (s.Length <= max) return s;
            return s.Substring(0, Math.Max(1, max - 1)) + "…";
        }

        // =====================================================================
        // 构建界面
        // =====================================================================
        private void StylePrimary(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = ColAccent;
            b.ForeColor = Color.White;
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            b.UseVisualStyleBackColor = false;
            b.FlatAppearance.MouseOverBackColor = ColAccentHover;
            b.FlatAppearance.MouseDownBackColor = ColAccentDown;
        }

        private void StyleSecondary(Button b)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.BorderColor = Color.FromArgb(214, 221, 232);
            b.BackColor = Color.White;
            b.ForeColor = ColText;
            b.Cursor = Cursors.Hand;
            b.TabStop = false;
            b.UseVisualStyleBackColor = false;
            b.FlatAppearance.MouseOverBackColor = Color.FromArgb(242, 245, 250);
            b.FlatAppearance.MouseDownBackColor = Color.FromArgb(232, 238, 247);
        }

        private void BuildUi()
        {
            header = new Panel();
            header.BackColor = ColBg;
            footer = new Panel();
            footer.BackColor = ColBg;

            lblTitle = new Label();
            lblTitle.AutoSize = true;
            lblTitle.Text = "窗口投屏";
            lblTitle.ForeColor = ColText;
            lblTitle.BackColor = ColBg;

            lblSub = new Label();
            lblSub.AutoSize = true;
            lblSub.Text = "选择要投出的窗口（可多选），一键镜像到扩展屏";
            lblSub.ForeColor = ColText2;
            lblSub.BackColor = ColBg;

            lblStatus = new Label();
            lblStatus.AutoSize = false;
            lblStatus.AutoEllipsis = true;
            lblStatus.TextAlign = ContentAlignment.MiddleLeft;
            lblStatus.ForeColor = ColText2;
            lblStatus.BackColor = ColBg;
            lblStatus.Text = "准备就绪";

            cboDisplay = new ComboBox();
            cboDisplay.DropDownStyle = ComboBoxStyle.DropDownList;
            cboDisplay.FlatStyle = FlatStyle.Flat;
            cboDisplay.DrawMode = DrawMode.OwnerDrawFixed;
            cboDisplay.BackColor = Color.White;
            cboDisplay.ForeColor = ColText;
            cboDisplay.IntegralHeight = false;
            cboDisplay.MaxDropDownItems = 10;
            cboDisplay.DrawItem += CboDrawItem;
            cboDisplay.SelectedIndexChanged += CboDisplayChanged;

            btnRefreshDisplay = new Button();
            btnRefreshDisplay.Text = "刷新屏幕";
            StyleSecondary(btnRefreshDisplay);
            btnRefreshDisplay.Click += delegate
            {
                RefreshDisplays();
                LayoutAll();
            };

            btnStart = new Button();
            btnStart.Text = "开始投屏";
            StylePrimary(btnStart);
            btnStart.Click += delegate { if (!projecting) StartProjection(); };

            btnStop = new Button();
            btnStop.Text = "停止投屏";
            StyleSecondary(btnStop);
            btnStop.Click += delegate { if (projecting) StopProjection(false); };

            lblFootHint = new Label();
            lblFootHint.AutoSize = true;
            lblFootHint.Text = "提示：点击卡片勾选/取消，可同时投多个窗口，投屏中切换会实时生效      快捷键：Ctrl+Alt+P 呼出本窗口 · Ctrl+Alt+S 停止投屏";
            lblFootHint.ForeColor = ColMuted;
            lblFootHint.BackColor = ColBg;

            lblFootVer = new Label();
            lblFootVer.AutoSize = true;
            lblFootVer.Text = "窗口投屏 v1.0";
            lblFootVer.ForeColor = ColMuted;
            lblFootVer.BackColor = ColBg;

            header.Controls.Add(lblTitle);
            header.Controls.Add(lblSub);
            header.Controls.Add(lblStatus);
            header.Controls.Add(cboDisplay);
            header.Controls.Add(btnRefreshDisplay);
            header.Controls.Add(btnStart);
            header.Controls.Add(btnStop);

            footer.Controls.Add(lblFootHint);
            footer.Controls.Add(lblFootVer);

            Controls.Add(header);
            Controls.Add(footer);

            uiReady = true;
        }

        private void CboDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= cboDisplay.Items.Count) return;
            bool sel = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (SolidBrush b = new SolidBrush(sel ? ColAccent : Color.White))
                e.Graphics.FillRectangle(b, e.Bounds);
            string txt = Convert.ToString(cboDisplay.Items[e.Index]);
            Rectangle tr = new Rectangle(e.Bounds.X + Sc(8), e.Bounds.Y, e.Bounds.Width - Sc(12), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, txt, fBody, tr, sel ? Color.White : ColText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }

        // =====================================================================
        // 布局
        // =====================================================================
        private void LayoutAll()
        {
            if (!uiReady) return;
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            if (W < 200 || H < 200) return;

            header.SetBounds(0, 0, W, Sc(132));
            footer.SetBounds(0, H - Sc(34), W, Sc(34));

            lblTitle.Location = new Point(Sc(26), Sc(11));
            lblSub.Location = new Point(Sc(28), Sc(50));

            int comboW = Sc(368);
            cboDisplay.Width = comboW;
            int r1y = Sc(16);
            cboDisplay.Location = new Point(W - Sc(26) - comboW, r1y);

            btnRefreshDisplay.Size = new Size(Sc(84), Sc(30));
            btnRefreshDisplay.Location = new Point(cboDisplay.Left - Sc(8) - btnRefreshDisplay.Width,
                cboDisplay.Top + (cboDisplay.Height - btnRefreshDisplay.Height) / 2);

            int btnH = Sc(38);
            int r2y = Sc(56);
            btnStart.Size = new Size(Sc(132), btnH);
            btnStop.Size = new Size(Sc(104), btnH);
            btnStart.Location = new Point(W - Sc(26) - btnStart.Width, r2y);
            btnStop.Location = new Point(btnStart.Left - Sc(10) - btnStop.Width, r2y);

            lblStatus.AutoSize = false;
            lblStatus.SetBounds(Sc(28), Sc(82), Math.Max(120, btnStop.Left - Sc(48)), Sc(28));

            lblFootHint.Location = new Point(Sc(26), Sc(8));
            lblFootVer.Location = new Point(W - Sc(26) - lblFootVer.Width, Sc(9));

            contentRect = new Rectangle(Sc(24), header.Bottom + Sc(2), W - Sc(48), footer.Top - header.Bottom - Sc(6));
            if (contentRect.Height < 60) contentRect = new Rectangle(contentRect.X, contentRect.Y, contentRect.Width, 60);

            RelayoutCards();
            UpdatePickerThumbs();
            Invalidate();
        }

        private void RelayoutCards()
        {
            int n = cards.Count;
            if (contentRect.Width <= 0) { maxScroll = 0; return; }

            int avail = contentRect.Width - Sc(18);
            if (avail < cardW) avail = cardW;
            cols = Math.Max(1, (avail + gapX) / (cardW + gapX));

            int rows = n == 0 ? 0 : (n + cols - 1) / cols;
            int totalH = 0;
            if (n > 0) totalH = Sc(4) + rows * cardH + (rows - 1) * gapY + Sc(10);
            maxScroll = Math.Max(0, totalH - contentRect.Height);
            if (scrollOffset > maxScroll) scrollOffset = maxScroll;
            if (scrollOffset < 0) scrollOffset = 0;

            int left = contentRect.X + Sc(2);
            int top = contentRect.Y + Sc(4) - scrollOffset;
            for (int i = 0; i < n; i++)
            {
                int col = i % cols;
                int row = i / cols;
                int x = left + col * (cardW + gapX);
                int y = top + row * (cardH + gapY);
                Card c = cards[i];
                c.Rect = new Rectangle(x, y, cardW, cardH);
                c.PreviewRect = new Rectangle(x + pad, y + pad + stripH + Sc(8), prevW, prevH);
            }
        }

        private void SetScroll(int v)
        {
            if (v < 0) v = 0;
            if (v > maxScroll) v = maxScroll;
            if (v == scrollOffset) return;
            scrollOffset = v;
            RelayoutCards();
            UpdatePickerThumbs();
            Invalidate();
        }

        private Rectangle GetScrollThumb()
        {
            int trackX = contentRect.Right - Sc(10);
            int trackW = Sc(6);
            int trackH = contentRect.Height;
            int thumbH = trackH;
            if (maxScroll > 0)
            {
                thumbH = (int)((long)trackH * trackH / (long)(trackH + maxScroll));
                if (thumbH < Sc(40)) thumbH = Sc(40);
                if (thumbH > trackH) thumbH = trackH;
            }
            int travel = trackH - thumbH;
            int thumbY = 0;
            if (maxScroll > 0 && travel > 0) thumbY = (int)((long)travel * scrollOffset / maxScroll);
            return new Rectangle(trackX, contentRect.Y + thumbY, trackW, thumbH);
        }

        // =====================================================================
        // 窗口枚举刷新
        // =====================================================================
        private void RefreshWindows()
        {
            List<WindowInfo> fresh;
            try { fresh = WindowEnumerator.Enumerate(); } catch { return; }

            Dictionary<IntPtr, WindowInfo> map = new Dictionary<IntPtr, WindowInfo>();
            foreach (WindowInfo w in fresh) map[w.Hwnd] = w;

            bool structural = false;
            bool visual = false;
            bool pickerDirty = false;
            bool projDirty = false;

            for (int i = cards.Count - 1; i >= 0; i--)
            {
                Card c = cards[i];
                if (!map.ContainsKey(c.Hwnd))
                {
                    UnregisterPickerThumb(c);
                    if (c.Icon != null) { try { c.Icon.Dispose(); } catch { } c.Icon = null; }
                    cards.RemoveAt(i);
                    cardMap.Remove(c.Hwnd);
                    if (hoverCard == c) hoverCard = null;
                    if (selected.Remove(c.Hwnd))
                    {
                        projDirty = true;
                        Flash("已选窗口已关闭，已从投屏中移除");
                    }
                    structural = true;
                }
            }

            foreach (WindowInfo w in fresh)
            {
                Card c;
                if (cardMap.TryGetValue(w.Hwnd, out c))
                {
                    if (c.Title != w.Title) { c.Title = w.Title; visual = true; projDirty = true; }
                    if (c.AppName != w.AppName) { c.AppName = w.AppName; visual = true; }
                    if (c.Minimized != w.Minimized)
                    {
                        c.Minimized = w.Minimized;
                        visual = true;
                        pickerDirty = true;
                        if (!w.Minimized) c.ThumbFailed = false;
                    }
                }
                else
                {
                    c = new Card();
                    c.Hwnd = w.Hwnd;
                    c.Title = w.Title;
                    c.AppName = w.AppName;
                    c.ExePath = w.ExePath;
                    c.Pid = w.Pid;
                    c.Minimized = w.Minimized;
                    try { c.Icon = WindowEnumerator.GetIcon(w.Hwnd, w.ExePath); } catch { c.Icon = null; }
                    cards.Add(c);
                    cardMap[w.Hwnd] = c;
                    structural = true;
                    visual = true;
                }
            }

            if (structural)
            {
                RelayoutCards();
                pickerDirty = true;
            }
            if (pickerDirty) UpdatePickerThumbs();
            if (projecting && projDirty) ApplySelectionToProjector();
            if (visual) Invalidate();
            if (structural || visual) UpdateStatus();
        }

        // =====================================================================
        // 选择器里的实时预览（DWM Thumbnail 直接画到主窗体上）
        // =====================================================================
        private void UnregisterPickerThumb(Card c)
        {
            if (c.ThumbRegistered)
            {
                try { Native.DwmUnregisterThumbnail(c.Thumb); } catch { }
                c.Thumb = IntPtr.Zero;
                c.ThumbRegistered = false;
            }
            c.ThumbVisible = false;
            c.HasPreview = false;
        }

        private void HidePickerThumb(Card c)
        {
            if (!c.ThumbRegistered) { c.ThumbVisible = false; c.HasPreview = false; return; }
            if (!c.ThumbVisible) { c.HasPreview = false; return; }
            Native.DWM_THUMBNAIL_PROPERTIES p = new Native.DWM_THUMBNAIL_PROPERTIES();
            p.dwFlags = Native.DWM_TNP_VISIBLE;
            p.fVisible = false;
            try { Native.DwmUpdateThumbnailProperties(c.Thumb, ref p); } catch { }
            c.ThumbVisible = false;
            c.HasPreview = false;
        }

        private void UpdatePickerThumbs()
        {
            if (!IsHandleCreated) return;
            if (contentRect.Width <= 0 || contentRect.Height <= 0) return;

            foreach (Card c in cards)
            {
                Rectangle prev = c.PreviewRect;
                Rectangle v = Rectangle.Intersect(prev, contentRect);
                bool eligible = !c.Minimized && !c.ThumbFailed && prev.Width > 0 && prev.Height > 0 && v.Width > 0 && v.Height > 0;
                if (!eligible)
                {
                    HidePickerThumb(c);
                    continue;
                }

                Native.RECT cr;
                int sw = 0, sh = 0;
                if (Native.GetClientRect(c.Hwnd, out cr) && cr.Width > 0 && cr.Height > 0)
                {
                    sw = cr.Width; sh = cr.Height;
                }
                else if (c.SrcW > 0 && c.SrcH > 0)
                {
                    sw = c.SrcW; sh = c.SrcH;
                }
                if (sw <= 0 || sh <= 0)
                {
                    HidePickerThumb(c);
                    continue;
                }
                c.SrcW = sw;
                c.SrcH = sh;

                if (!c.ThumbRegistered)
                {
                    IntPtr id;
                    int hr = Native.DwmRegisterThumbnail(this.Handle, c.Hwnd, out id);
                    if (hr != 0)
                    {
                        c.ThumbFailed = true;
                        c.HasPreview = false;
                        continue;
                    }
                    c.Thumb = id;
                    c.ThumbRegistered = true;
                    c.ThumbVisible = false;
                }

                Native.DWM_THUMBNAIL_PROPERTIES p = new Native.DWM_THUMBNAIL_PROPERTIES();
                p.dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_RECTSOURCE | Native.DWM_TNP_OPACITY | Native.DWM_TNP_VISIBLE | Native.DWM_TNP_SOURCECLIENTAREAONLY;
                p.opacity = 255;
                p.fVisible = true;
                p.fSourceClientAreaOnly = true;
                Native.RECT dest;
                dest.Left = v.Left; dest.Top = v.Top; dest.Right = v.Right; dest.Bottom = v.Bottom;
                p.rcDestination = dest;

                int sl = 0, st = 0, sr = sw, sb = sh;
                if (v != prev)
                {
                    double sx = (double)sw / (double)prev.Width;
                    double sy = (double)sh / (double)prev.Height;
                    sl = (int)Math.Round((v.Left - prev.Left) * sx);
                    st = (int)Math.Round((v.Top - prev.Top) * sy);
                    sr = (int)Math.Round((v.Right - prev.Left) * sx);
                    sb = (int)Math.Round((v.Bottom - prev.Top) * sy);
                    if (sl < 0) sl = 0;
                    if (st < 0) st = 0;
                    if (sr > sw) sr = sw;
                    if (sb > sh) sb = sh;
                    if (sr <= sl) sr = Math.Min(sw, sl + 1);
                    if (sb <= st) sb = Math.Min(sh, st + 1);
                }
                Native.RECT src;
                src.Left = sl; src.Top = st; src.Right = sr; src.Bottom = sb;
                p.rcSource = src;

                int hr2 = Native.DwmUpdateThumbnailProperties(c.Thumb, ref p);
                if (hr2 != 0)
                {
                    UnregisterPickerThumb(c);
                    c.ThumbFailed = true;
                    c.HasPreview = false;
                    continue;
                }
                c.ThumbVisible = true;
                c.HasPreview = true;
            }
        }

        // =====================================================================
        // 绘制
        // =====================================================================
        void DrawCard(Graphics g, Card c)
        {
            Rectangle r = c.Rect;
            bool sel = selected.Contains(c.Hwnd);
            bool hov = (c == hoverCard);

            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // 卡片背景与边框
            Rectangle body = new Rectangle(r.X, r.Y, r.Width - 1, r.Height - 1);
            using (GraphicsPath path = RoundRect(body, Sc(10)))
            {
                using (SolidBrush b = new SolidBrush(sel ? ColCardSel : ColCard)) g.FillPath(b, path);
            }
            {
                Color bc = sel ? ColAccent : (hov ? ColBorderHover : ColBorder);
                float bw = sel ? 2f : 1f;
                Rectangle br = sel ? new Rectangle(r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3) : body;
                using (Pen pen = new Pen(bc, bw))
                using (GraphicsPath bp = RoundRect(br, Sc(10)))
                {
                    g.DrawPath(pen, bp);
                }
            }

            // 顶部条：选择圈 + 图标 + 应用名
            int stripY = r.Y + pad;
            int d = Sc(20);
            Rectangle circle = new Rectangle(r.X + pad, stripY + (stripH - d) / 2, d, d);
            if (sel)
            {
                using (SolidBrush b = new SolidBrush(ColAccent)) g.FillEllipse(b, circle);
                using (Pen pen = new Pen(Color.White, Math.Max(1.8f, Sc(2f))))
                {
                    int cx = circle.X + circle.Width / 2;
                    int cy = circle.Y + circle.Height / 2;
                    float u = S;
                    PointF[] pts = new PointF[]
                    {
                        new PointF(cx - 4.3f * u, cy + 0.2f * u),
                        new PointF(cx - 1.2f * u, cy + 3.3f * u),
                        new PointF(cx + 4.7f * u, cy - 3.1f * u)
                    };
                    g.DrawLines(pen, pts);
                }
            }
            else
            {
                using (SolidBrush b = new SolidBrush(c.Minimized ? Color.FromArgb(245, 247, 250) : Color.White)) g.FillEllipse(b, circle);
                using (Pen pen = new Pen(c.Minimized ? ColBorder : ColBorderHover, 1.4f)) g.DrawEllipse(pen, circle);
            }

            int ix = circle.Right + Sc(8);
            int iy = stripY + (stripH - Sc(16)) / 2;
            if (c.Icon != null)
            {
                InterpolationMode old = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(c.Icon, new Rectangle(ix, iy, Sc(16), Sc(16)));
                g.InterpolationMode = old;
            }
            else
            {
                Rectangle fr = new Rectangle(ix, iy, Sc(16), Sc(16));
                using (GraphicsPath fp = RoundRect(fr, Sc(4)))
                using (SolidBrush b = new SolidBrush(Color.FromArgb(226, 234, 250)))
                    g.FillPath(b, fp);
                string ch = c.AppName.Length > 0 ? c.AppName.Substring(0, 1).ToUpperInvariant() : "?";
                TextRenderer.DrawText(g, ch, fTiny, fr, ColAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            int tx = ix + Sc(16) + Sc(6);
            int tagW = 0;
            if (c.Minimized)
            {
                tagW = Sc(54);
                Rectangle tagRect = new Rectangle(r.Right - pad - tagW - Sc(2), stripY, tagW, stripH);
                TextRenderer.DrawText(g, "已最小化", fSmall, tagRect, ColWarn,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            int maxTextW = r.Right - pad - Sc(2) - tagW - tx - (c.Minimized ? Sc(6) : 0);
            if (maxTextW > Sc(20))
            {
                Rectangle tr = new Rectangle(tx, stripY, maxTextW, stripH);
                TextRenderer.DrawText(g, c.AppName, fSmall, tr, c.Minimized ? ColMuted : ColText2,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            // 预览区
            Rectangle pr = c.PreviewRect;
            using (SolidBrush b = new SolidBrush(ColPreviewBg)) g.FillRectangle(b, pr);
            if (!c.HasPreview)
            {
                string msg = c.Minimized ? "已最小化，恢复后可投" : (c.ThumbFailed ? "无法预览此窗口" : "预览加载中…");
                TextRenderer.DrawText(g, msg, fSmall, pr, ColMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            g.SmoothingMode = SmoothingMode.Default;
            using (Pen pen = new Pen(Color.FromArgb(223, 229, 238), 1f))
            {
                g.DrawRectangle(pen, pr.X - 1, pr.Y - 1, pr.Width + 1, pr.Height + 1);
            }

            // 窗口标题
            int titleY = pr.Bottom + Sc(10);
            Rectangle titleRect = new Rectangle(r.X + pad, titleY, prevW, titleH);
            TextRenderer.DrawText(g, c.Title, fCardTitle, titleRect, c.Minimized ? ColMuted : ColText,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            g.Restore(state);
        }

        void DrawScrollbar(Graphics g)
        {
            if (maxScroll <= 0) return;
            int trackW = Sc(6);
            Rectangle track = new Rectangle(contentRect.Right - Sc(10), contentRect.Y, trackW, contentRect.Height);
            using (GraphicsPath p = RoundRect(track, trackW / 2))
            using (SolidBrush b = new SolidBrush(Color.FromArgb(229, 233, 241)))
                g.FillPath(b, p);
            Rectangle thumb = GetScrollThumb();
            using (GraphicsPath p = RoundRect(thumb, trackW / 2))
            using (SolidBrush b = new SolidBrush(dragScroll ? Color.FromArgb(128, 142, 162) : Color.FromArgb(176, 187, 204)))
                g.FillPath(b, p);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(ColBg);
            if (contentRect.Width <= 0) return;

            GraphicsState state = g.Save();
            g.SetClip(contentRect);

            if (cards.Count == 0)
            {
                Rectangle er = contentRect;
                TextRenderer.DrawText(g, "没有找到可投放的窗口", fEmptyTitle,
                    new Rectangle(er.X, er.Y + er.Height / 2 - Sc(44), er.Width, Sc(36)), ColText2,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                TextRenderer.DrawText(g, "打开你要展示的程序后，窗口会自动出现在这里", fBody,
                    new Rectangle(er.X, er.Y + er.Height / 2 + Sc(4), er.Width, Sc(28)), ColMuted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            else
            {
                foreach (Card c in cards)
                {
                    if (c.Rect.Bottom < contentRect.Top - 2 || c.Rect.Top > contentRect.Bottom + 2) continue;
                    DrawCard(g, c);
                }
            }
            g.Restore(state);

            DrawScrollbar(g);
        }

        // =====================================================================
        // 鼠标交互
        // =====================================================================
        private Card HitCard(Point p)
        {
            if (!contentRect.Contains(p)) return null;
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i].Rect.Contains(p)) return cards[i];
            }
            return null;
        }

        private void InvalidateCard(Card c)
        {
            if (c == null) return;
            Invalidate(new Rectangle(c.Rect.X - 4, c.Rect.Y - 4, c.Rect.Width + 8, c.Rect.Height + 8));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragScroll)
            {
                int trackH = contentRect.Height;
                int thumbH = GetScrollThumb().Height;
                int travel = trackH - thumbH;
                if (travel > 0)
                {
                    int delta = e.Y - dragStartY;
                    int v = dragStartOffset + (int)((long)delta * maxScroll / travel);
                    SetScroll(v);
                }
                return;
            }

            Card hc = HitCard(e.Location);
            if (hc != hoverCard)
            {
                Card old = hoverCard;
                hoverCard = hc;
                if (old != null) InvalidateCard(old);
                if (hc != null) InvalidateCard(hc);
            }
            Cursor cur = hc != null ? Cursors.Hand : Cursors.Default;
            if (Cursor != cur) Cursor = cur;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (!contentRect.Contains(e.Location)) return;

            if (maxScroll > 0 && e.X >= contentRect.Right - Sc(18))
            {
                Rectangle thumb = GetScrollThumb();
                if (thumb.Contains(e.Location))
                {
                    dragScroll = true;
                    dragStartY = e.Y;
                    dragStartOffset = scrollOffset;
                    Capture = true;
                    Invalidate();
                    return;
                }
                int dir = e.Y < thumb.Top ? -1 : 1;
                SetScroll(scrollOffset + dir * Math.Max(Sc(60), contentRect.Height * 3 / 4));
                return;
            }

            Card c = HitCard(e.Location);
            if (c != null) ToggleCard(c);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragScroll)
            {
                dragScroll = false;
                Capture = false;
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (cards.Count == 0 || maxScroll <= 0) return;
            int step = Sc(96);
            int v = scrollOffset - (e.Delta * step) / 120;
            SetScroll(v);
        }

        private void ToggleCard(Card c)
        {
            if (c == null) return;
            if (c.Minimized)
            {
                Flash("「" + Truncate(c.Title, 16) + "」已最小化，恢复窗口后再选");
                return;
            }
            if (selected.Contains(c.Hwnd))
            {
                selected.Remove(c.Hwnd);
            }
            else
            {
                if (selected.Count >= 9)
                {
                    Flash("最多同时投 9 个窗口");
                    return;
                }
                selected.Add(c.Hwnd);
            }
            InvalidateCard(c);
            UpdateStatus();
            if (projecting) ApplySelectionToProjector();
        }

        // =====================================================================
        // 显示器 & 投屏控制
        // =====================================================================
        private DisplayInfo CurrentDisplay()
        {
            if (displayIndex >= 0 && displayIndex < displays.Count) return displays[displayIndex];
            return null;
        }

        private void CboDisplayChanged(object sender, EventArgs e)
        {
            if (syncingCombo) return;
            if (cboDisplay.SelectedIndex < 0 || cboDisplay.SelectedIndex >= displays.Count) return;
            if (cboDisplay.SelectedIndex == displayIndex) return;
            displayIndex = cboDisplay.SelectedIndex;
            if (projecting)
            {
                StopProjection(true);
                StartProjection();
            }
            else
            {
                UpdateStatus();
            }
        }

        private void RefreshDisplays()
        {
            string prevDev = null;
            DisplayInfo cur = CurrentDisplay();
            if (cur != null) prevDev = cur.DeviceName;

            List<DisplayInfo> fresh;
            try { fresh = DisplayService.GetAll(); } catch { fresh = new List<DisplayInfo>(); }
            displays.Clear();
            displays.AddRange(fresh);

            int idx = 0;
            bool found = false;
            if (prevDev != null)
            {
                for (int i = 0; i < displays.Count; i++)
                {
                    if (displays[i].DeviceName == prevDev) { idx = i; found = true; break; }
                }
            }
            if (!found)
            {
                for (int i = 0; i < displays.Count; i++)
                {
                    if (!displays[i].IsPrimary) { idx = i; found = true; break; }
                }
                if (!found) idx = 0;
            }
            if (displays.Count == 0) idx = 0;
            if (idx >= displays.Count) idx = 0;
            displayIndex = idx;

            syncingCombo = true;
            cboDisplay.Items.Clear();
            foreach (DisplayInfo d in displays) cboDisplay.Items.Add(d.Title);
            if (displays.Count > 0) cboDisplay.SelectedIndex = displayIndex;
            syncingCombo = false;

            if (projecting && projector != null)
            {
                DisplayInfo match = null;
                foreach (DisplayInfo d in displays)
                {
                    if (d.DeviceName == projectorDevice) { match = d; break; }
                }
                if (match == null)
                {
                    StopProjection(true);
                    Flash("投放屏已断开，已停止投屏");
                }
                else
                {
                    projector.UpdateBounds(match.Bounds);
                }
            }
            UpdateStatus();
            UpdateButtons();
        }

        private void StartProjection()
        {
            if (projecting) return;
            if (selected.Count == 0)
            {
                Flash("请先在下方点选要投出的窗口");
                return;
            }
            if (displays.Count == 0) RefreshDisplays();
            if (displays.Count == 0)
            {
                Flash("没有可用的显示器");
                return;
            }
            if (displayIndex < 0 || displayIndex >= displays.Count) displayIndex = 0;
            DisplayInfo d = displays[displayIndex];

            try
            {
                ProjectionForm pf = new ProjectionForm();
                pf.ShowOnDisplay(d.Bounds);
                projector = pf;
                projectorDevice = d.DeviceName;
                projecting = true;
                ApplySelectionToProjector();
                UpdateButtons();
                UpdateStatus();
            }
            catch (Exception ex)
            {
                try { if (projector != null) { projector.Close(); projector.Dispose(); projector = null; } } catch { }
                projecting = false;
                projectorDevice = "";
                UpdateButtons();
                Flash("启动投屏失败：" + ex.Message);
            }
        }

        private void StopProjection(bool silent)
        {
            if (projector != null)
            {
                try { projector.Close(); } catch { }
                try { projector.Dispose(); } catch { }
                projector = null;
            }
            projecting = false;
            projectorDevice = "";
            UpdateButtons();
            if (!silent) Flash("已停止投屏");
            else UpdateStatus();
        }

        private void ApplySelectionToProjector()
        {
            if (!projecting || projector == null) return;
            List<ProjectionForm.Source> list = new List<ProjectionForm.Source>();
            foreach (Card c in cards)
            {
                if (!selected.Contains(c.Hwnd)) continue;
                ProjectionForm.Source s = new ProjectionForm.Source();
                s.Hwnd = c.Hwnd;
                s.Title = c.Title;
                s.Minimized = c.Minimized;
                list.Add(s);
            }
            projector.SetSources(list);
        }

        private void UpdateButtons()
        {
            if (btnStart == null) return;
            btnStart.Enabled = !projecting;
            btnStart.BackColor = projecting ? Color.FromArgb(188, 202, 226) : ColAccent;
            btnStop.Enabled = projecting;
            btnStop.ForeColor = projecting ? ColText : ColMuted;
        }

        private void Flash(string msg)
        {
            flashMsg = msg;
            flashUntil = DateTime.Now.AddSeconds(3.2);
            flashShown = true;
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            if (lblStatus == null) return;
            string text;
            Color color = ColText2;

            if (flashShown && flashMsg != null)
            {
                text = flashMsg;
                color = ColWarn;
            }
            else if (projecting)
            {
                DisplayInfo d = CurrentDisplay();
                text = "● 正在投屏：" + (d != null ? d.ShortTitle : "") + " · " + selected.Count + " 个窗口";
                if (d != null && d.IsPrimary) text += "（占满主屏，按 Ctrl+Alt+S 停止）";
                color = ColAccent;
            }
            else
            {
                bool hasExt = false;
                foreach (DisplayInfo d in displays)
                {
                    if (!d.IsPrimary) { hasExt = true; break; }
                }
                if (!hasExt)
                {
                    text = "未检测到扩展屏：接好 HDMI 后按 Win+P 选「扩展」，再点「刷新屏幕」";
                    color = ColWarn;
                }
                else if (selected.Count == 0)
                {
                    text = "在下方点选要投出的窗口（可多选），再点右侧「开始投屏」";
                }
                else
                {
                    text = "已选 " + selected.Count + " 个窗口，点右侧「开始投屏」";
                    color = ColText;
                }
            }
            lblStatus.Text = text;
            lblStatus.ForeColor = color;
        }

        // =====================================================================
        // 生命周期 / 热键 / 托盘
        // =====================================================================
        private void PollTick(object sender, EventArgs e)
        {
            RefreshWindows();
            if (flashShown && DateTime.Now >= flashUntil)
            {
                flashShown = false;
                flashMsg = null;
                UpdateStatus();
            }
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            RefreshDisplays();
            RefreshWindows();
            LayoutAll();
            UpdateButtons();
            UpdateStatus();

            try
            {
                Native.RegisterHotKey(Handle, HOTKEY_SHOW, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, (uint)Keys.P);
                Native.RegisterHotKey(Handle, HOTKEY_STOP, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT, (uint)Keys.S);
            }
            catch { }

            SetupTray();

            pollTimer = new Timer();
            pollTimer.Interval = 1000;
            pollTimer.Tick += PollTick;
            pollTimer.Start();
        }

        private void SetupTray()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("显示控制窗口", null, delegate { BringToFrontUi(); });
            trayMenu.Items.Add("停止投屏", null, delegate { if (projecting) StopProjection(false); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("退出", null, delegate { Close(); });

            tray = new NotifyIcon();
            tray.Icon = this.Icon != null ? this.Icon : SystemIcons.Application;
            tray.Text = "窗口投屏";
            tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { BringToFrontUi(); };
            tray.Visible = true;
        }

        private void BringToFrontUi()
        {
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Show();
            Activate();
            try { Native.SetForegroundWindow(Handle); } catch { }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_SHOW) BringToFrontUi();
                else if (id == HOTKEY_STOP) { if (projecting) StopProjection(false); }
                return;
            }
            if (m.Msg == Native.WM_DISPLAYCHANGE)
            {
                base.WndProc(ref m);
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        RefreshDisplays();
                        ApplyDpi();
                        LayoutAll();
                    });
                }
                catch { }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            ApplyDpi();
            LayoutAll();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (uiReady && IsHandleCreated) LayoutAll();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { if (pollTimer != null) pollTimer.Stop(); } catch { }
            try
            {
                if (projector != null)
                {
                    projector.Close();
                    projector.Dispose();
                    projector = null;
                }
            }
            catch { }
            try
            {
                foreach (Card c in cards) UnregisterPickerThumb(c);
            }
            catch { }
            try
            {
                Native.UnregisterHotKey(Handle, HOTKEY_SHOW);
                Native.UnregisterHotKey(Handle, HOTKEY_STOP);
            }
            catch { }
            try
            {
                if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
            }
            catch { }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { if (pollTimer != null) pollTimer.Dispose(); } catch { }
            try { if (trayMenu != null) trayMenu.Dispose(); } catch { }
            foreach (Card c in cards)
            {
                if (c.Icon != null) { try { c.Icon.Dispose(); } catch { } }
            }
            DisposeFonts();
            base.OnFormClosed(e);
        }
    }
}