using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace WindowRelay
{
    /// <summary>
    /// 副屏（或主屏）上的无边框全屏镜像窗口。所有缩略图都由 DWM 直接合成，本进程几乎不做像素拷贝。
    /// </summary>
    public class ProjectionForm : Form
    {
        public class Source
        {
            public IntPtr Hwnd;
            public string Title = "";
            public bool Minimized;
        }

        private class Tile
        {
            public IntPtr Hwnd;
            public string Title = "";
            public IntPtr Thumb;
            public bool Reg;
            public bool Failed;
            public bool Minimized;
            public bool ShowThumb;
            public int SrcW;
            public int SrcH;
            public Rectangle Cell;
            public Rectangle Fit;
        }

        private readonly List<Tile> tiles = new List<Tile>();
        private Timer stateTimer;
        private Rectangle lastBounds;
        private bool hasBounds;

        private float fontDpi = 0f;
        private Font fontCellTitle, fontCellSub, fontIdleTitle, fontIdleSub;

        private const int Gap = 6;

        public ProjectionForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.Black;
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable, false);
            Text = "窗口投屏";

            stateTimer = new Timer();
            stateTimer.Interval = 260;
            stateTimer.Tick += delegate { OnStateTick(); };
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= (int)(Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST);
                return cp;
            }
        }

        public void ShowOnDisplay(Rectangle bounds)
        {
            lastBounds = bounds;
            hasBounds = true;
            Bounds = bounds;
            Show();
            Native.SetWindowPos(this.Handle, Native.HWND_TOPMOST, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOOWNERZORDER);
            stateTimer.Start();
        }

        public void UpdateBounds(Rectangle bounds)
        {
            lastBounds = bounds;
            hasBounds = true;
            Bounds = bounds;
            Native.SetWindowPos(this.Handle, Native.HWND_TOPMOST, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOOWNERZORDER);
            Relayout();
            Invalidate();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (hasBounds)
            {
                Bounds = lastBounds;
                Native.SetWindowPos(this.Handle, Native.HWND_TOPMOST, lastBounds.X, lastBounds.Y, lastBounds.Width, lastBounds.Height,
                    Native.SWP_NOACTIVATE | Native.SWP_SHOWWINDOW | Native.SWP_NOOWNERZORDER);
            }
            Relayout();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (IsHandleCreated && ClientSize.Width > 0 && ClientSize.Height > 0)
            {
                Relayout();
                Invalidate();
            }
        }

        public void SetSources(List<Source> srcs)
        {
            if (srcs == null) srcs = new List<Source>();

            // 移除不再需要的窗口
            for (int i = tiles.Count - 1; i >= 0; i--)
            {
                bool found = false;
                foreach (Source s in srcs)
                {
                    if (s.Hwnd == tiles[i].Hwnd) { found = true; break; }
                }
                if (!found)
                {
                    RemoveTile(tiles[i]);
                    tiles.RemoveAt(i);
                }
            }

            // 新增或更新
            foreach (Source s in srcs)
            {
                Tile t = null;
                foreach (Tile x in tiles)
                {
                    if (x.Hwnd == s.Hwnd) { t = x; break; }
                }
                if (t == null)
                {
                    t = new Tile();
                    t.Hwnd = s.Hwnd;
                    t.Title = s.Title;
                    t.Minimized = s.Minimized;
                    tiles.Add(t);
                }
                else
                {
                    t.Title = s.Title;
                }
            }

            // 按用户选中的顺序排列
            List<Tile> ordered = new List<Tile>();
            foreach (Source s in srcs)
            {
                foreach (Tile x in tiles)
                {
                    if (x.Hwnd == s.Hwnd) { ordered.Add(x); break; }
                }
            }
            tiles.Clear();
            tiles.AddRange(ordered);

            if (IsHandleCreated)
            {
                Relayout();
                Invalidate();
            }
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

        private void Relayout()
        {
            int n = tiles.Count;
            if (n == 0) return;
            int W = ClientSize.Width;
            int H = ClientSize.Height;
            if (W <= 10 || H <= 10) return;

            int cols = (int)Math.Ceiling(Math.Sqrt(n));
            if (cols < 1) cols = 1;
            int rows = (int)Math.Ceiling((double)n / cols);

            int index = 0;
            int row = 0;
            while (index < n && row < rows)
            {
                int count = Math.Min(cols, n - index);
                double cellW = (double)W / cols;
                double cellH = (double)H / rows;
                double startX = (W - count * cellW) / 2.0;
                for (int k = 0; k < count; k++)
                {
                    Tile t = tiles[index + k];
                    t.Cell = Rectangle.FromLTRB(
                        (int)Math.Round(startX + k * cellW) + Gap / 2,
                        (int)Math.Round(row * cellH) + Gap / 2,
                        (int)Math.Round(startX + (k + 1) * cellW) - Gap / 2,
                        (int)Math.Round((row + 1) * cellH) - Gap / 2);
                    UpdateTile(t, true);
                }
                index += count;
                row++;
            }
        }

        private static Rectangle FitRect(int srcW, int srcH, Rectangle cell)
        {
            if (srcW <= 0 || srcH <= 0 || cell.Width <= 0 || cell.Height <= 0) return cell;
            double ar = (double)srcW / (double)srcH;
            int w = cell.Width;
            int h = (int)Math.Round(w / ar);
            if (h > cell.Height)
            {
                h = cell.Height;
                w = (int)Math.Round(h * ar);
            }
            if (w < 1) w = 1;
            if (h < 1) h = 1;
            int x = cell.X + (cell.Width - w) / 2;
            int y = cell.Y + (cell.Height - h) / 2;
            return new Rectangle(x, y, w, h);
        }

        private void UpdateTile(Tile t, bool force)
        {
            if (!Native.IsWindow(t.Hwnd) || !Native.IsWindowVisible(t.Hwnd))
            {
                HideThumb(t);
                t.ShowThumb = false;
                return;
            }

            bool minimized = Native.IsIconic(t.Hwnd);
            t.Minimized = minimized;
            if (minimized)
            {
                HideThumb(t);
                t.ShowThumb = false;
                return;
            }

            Native.RECT cr;
            if (!Native.GetClientRect(t.Hwnd, out cr) || cr.Width <= 0 || cr.Height <= 0)
            {
                HideThumb(t);
                t.ShowThumb = false;
                return;
            }

            t.SrcW = cr.Width;
            t.SrcH = cr.Height;
            t.Fit = FitRect(t.SrcW, t.SrcH, t.Cell);

            if (!t.Reg)
            {
                IntPtr id;
                int hr = Native.DwmRegisterThumbnail(this.Handle, t.Hwnd, out id);
                if (hr != 0)
                {
                    t.Failed = true;
                    t.ShowThumb = false;
                    return;
                }
                t.Thumb = id;
                t.Reg = true;
            }

            Native.DWM_THUMBNAIL_PROPERTIES props = new Native.DWM_THUMBNAIL_PROPERTIES();
            props.dwFlags = Native.DWM_TNP_RECTDESTINATION | Native.DWM_TNP_OPACITY | Native.DWM_TNP_VISIBLE | Native.DWM_TNP_SOURCECLIENTAREAONLY;
            props.rcDestination = Native.RECT.FromRect(t.Fit);
            props.opacity = 255;
            props.fVisible = true;
            props.fSourceClientAreaOnly = true;

            int hr2 = Native.DwmUpdateThumbnailProperties(t.Thumb, ref props);
            if (hr2 != 0)
            {
                Native.DwmUnregisterThumbnail(t.Thumb);
                t.Reg = false;
                t.Thumb = IntPtr.Zero;
                t.Failed = true;
                t.ShowThumb = false;
                return;
            }
            t.Failed = false;
            t.ShowThumb = true;
        }

        private void HideThumb(Tile t)
        {
            if (!t.Reg) return;
            Native.DWM_THUMBNAIL_PROPERTIES props = new Native.DWM_THUMBNAIL_PROPERTIES();
            props.dwFlags = Native.DWM_TNP_VISIBLE;
            props.fVisible = false;
            Native.DwmUpdateThumbnailProperties(t.Thumb, ref props);
        }

        private void RemoveTile(Tile t)
        {
            if (t.Reg)
            {
                Native.DwmUnregisterThumbnail(t.Thumb);
                t.Reg = false;
                t.Thumb = IntPtr.Zero;
            }
        }

        private void OnStateTick()
        {
            if (tiles.Count == 0) return;
            bool relayout = false;
            for (int i = tiles.Count - 1; i >= 0; i--)
            {
                Tile t = tiles[i];
                if (!Native.IsWindow(t.Hwnd) || !Native.IsWindowVisible(t.Hwnd))
                {
                    RemoveTile(t);
                    tiles.RemoveAt(i);
                    relayout = true;
                    continue;
                }
                bool wasShow = t.ShowThumb;
                Rectangle wasFit = t.Fit;
                bool wasMin = t.Minimized;
                UpdateTile(t, false);
                if (wasShow != t.ShowThumb || wasMin != t.Minimized || wasFit != t.Fit)
                {
                    Invalidate(t.Cell);
                    Invalidate(new Rectangle(t.Cell.X - 2, t.Cell.Y - 2, t.Cell.Width + 4, t.Cell.Height + 4));
                }
            }
            if (relayout)
            {
                Relayout();
                Invalidate();
            }
        }

        private void EnsureFonts(float dpi)
        {
            if (fontCellTitle != null && Math.Abs(fontDpi - dpi) < 1.0f) return;
            DisposeFonts();
            fontDpi = dpi;
            float k = dpi / 96f;
            fontCellTitle = new Font("Microsoft YaHei UI", 13.5f * k, FontStyle.Regular, GraphicsUnit.Point);
            fontCellSub = new Font("Microsoft YaHei UI", 9.5f * k, FontStyle.Regular, GraphicsUnit.Point);
            fontIdleTitle = new Font("Microsoft YaHei UI", 19f * k, FontStyle.Bold, GraphicsUnit.Point);
            fontIdleSub = new Font("Microsoft YaHei UI", 10.5f * k, FontStyle.Regular, GraphicsUnit.Point);
        }

        private void DisposeFonts()
        {
            if (fontCellTitle != null) { fontCellTitle.Dispose(); fontCellTitle = null; }
            if (fontCellSub != null) { fontCellSub.Dispose(); fontCellSub = null; }
            if (fontIdleTitle != null) { fontIdleTitle.Dispose(); fontIdleTitle = null; }
            if (fontIdleSub != null) { fontIdleSub.Dispose(); fontIdleSub = null; }
        }

        private static StringFormat CenterFormat()
        {
            StringFormat sf = new StringFormat();
            sf.Alignment = StringAlignment.Center;
            sf.LineAlignment = StringAlignment.Center;
            sf.Trimming = StringTrimming.EllipsisCharacter;
            sf.FormatFlags = StringFormatFlags.NoWrap;
            return sf;
        }

        private void DrawCellText(Graphics g, Rectangle cell, string title, string sub)
        {
            float w = cell.Width - 56f;
            if (w < 80f) w = cell.Width;
            float cx = cell.X + cell.Width / 2f;
            float cy = cell.Y + cell.Height / 2f;

            using (StringFormat sf = CenterFormat())
            using (SolidBrush b1 = new SolidBrush(Color.FromArgb(224, 230, 238)))
            using (SolidBrush b2 = new SolidBrush(Color.FromArgb(146, 156, 172)))
            {
                RectangleF r1 = new RectangleF(cx - w / 2f, cy - 46f, w, 38f);
                g.DrawString(title, fontCellTitle, b1, r1, sf);
                RectangleF r2 = new RectangleF(cx - w / 2f, cy + 2f, w, 30f);
                g.DrawString(sub, fontCellSub, b2, r2, sf);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.Black);
            EnsureFonts(g.DpiY);

            if (tiles.Count == 0)
            {
                float w = ClientSize.Width;
                float h = ClientSize.Height;
                float bw = Math.Min(w - 60f, 900f);
                using (StringFormat sf = CenterFormat())
                using (SolidBrush b1 = new SolidBrush(Color.FromArgb(200, 208, 220)))
                using (SolidBrush b2 = new SolidBrush(Color.FromArgb(130, 140, 156)))
                {
                    RectangleF r1 = new RectangleF((w - bw) / 2f, h / 2f - 70f, bw, 56f);
                    g.DrawString("窗口投屏", fontIdleTitle, b1, r1, sf);
                    RectangleF r2 = new RectangleF((w - bw) / 2f, h / 2f + 4f, bw, 34f);
                    g.DrawString("请在主屏的「窗口投屏」里勾选要展示的窗口", fontIdleSub, b2, r2, sf);
                }
                return;
            }

            using (SolidBrush box = new SolidBrush(Color.FromArgb(17, 21, 28)))
            {
                foreach (Tile t in tiles)
                {
                    if (t.ShowThumb) continue;
                    Rectangle c = t.Cell;
                    if (c.Width < 30 || c.Height < 30) continue;
                    using (GraphicsPath p = RoundRect(c, 12))
                    {
                        g.FillPath(box, p);
                    }
                    string title = t.Title ?? "";
                    if (title.Length > 28) title = title.Substring(0, 27) + "…";
                    if (t.Minimized)
                    {
                        DrawCellText(g, c, "「" + title + "」已最小化", "恢复该窗口后会自动继续显示");
                    }
                    else if (t.Failed)
                    {
                        DrawCellText(g, c, "无法显示「" + title + "」", "此窗口暂不支持实时镜像");
                    }
                    else
                    {
                        DrawCellText(g, c, "「" + title + "」", "当前不可用");
                    }
                }
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { stateTimer.Stop(); stateTimer.Dispose(); } catch { }
            foreach (Tile t in tiles) RemoveTile(t);
            tiles.Clear();
            DisposeFonts();
            base.OnFormClosed(e);
        }
    }
}