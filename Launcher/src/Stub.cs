// DOOMProjectBrutality.exe launcher stub.
// The Builder appends a payload (GZDoom engine + WADs + Project Brutality pk3 + menu pk3)
// to the end of this exe. On first run the payload is unpacked to
// %LOCALAPPDATA%\DOOMProjectBrutality\game. Then a game selection screen is shown;
// picking a game starts GZDoom straight into it. The in-game menu (F2 or L3+R3)
// can quit back to this selection screen.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("DOOM: Project Brutality")]
[assembly: AssemblyProduct("DOOM: Project Brutality")]

static class Stub
{
    public const string AppTitle = "DOOM: Project Brutality";
    const string TrailerMagic = "PBPAYLD1";
    const string PakMagic = "PBPAK001";
    public const string ReturnMarker = "PBLAUNCHER:RETURN";

    public static string RootDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DOOMProjectBrutality"); } }
    public static string GameDir { get { return Path.Combine(RootDir, "game"); } }
    // WADs added from the launcher (INSTALL). Kept apart from GameDir, which is replaced when a
    // new exe is unpacked, and from saves\<game id>, which installing never touches.
    public static string InstallDir { get { return Path.Combine(RootDir, "installed"); } }

    [STAThread]
    static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            string self = Application.ExecutablePath;
            long payloadOffset;
            string buildId;
            using (var fs = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                payloadOffset = FindPayload(fs);
                if (payloadOffset < 0)
                {
                    MessageBox.Show("This launcher has no game data attached.\nCreate it with Builder.exe.", AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return 1;
                }
                fs.Position = payloadOffset;
                var br = new BinaryReader(fs);
                if (Encoding.ASCII.GetString(br.ReadBytes(8)) != PakMagic) throw new InvalidDataException("Corrupt game data.");
                buildId = br.ReadString();
            }

            string idFile = Path.Combine(GameDir, "build.id");
            bool upToDate = File.Exists(idFile) && File.ReadAllText(idFile).Trim() == buildId
                            && File.Exists(Path.Combine(GameDir, "gzdoom.exe"))
                            && File.Exists(Path.Combine(GameDir, "games.txt"));
            if (!upToDate)
            {
                if (!ExtractWithProgress(self, payloadOffset, buildId)) return 1;
            }

            var games = GameInfo.Load(Path.Combine(GameDir, "games.txt"));
            if (games.Count == 0) throw new InvalidDataException("No games were included when this launcher was built.");
            Application.Run(new LauncherForm(games, args));
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not start " + AppTitle + ":\n\n" + ex.Message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    // Trailer: [int64 payloadOffset][8 bytes "PBPAYLD1"] at the very end of the file.
    static long FindPayload(FileStream fs)
    {
        if (fs.Length < 16) return -1;
        fs.Position = fs.Length - 16;
        var br = new BinaryReader(fs);
        long off = br.ReadInt64();
        string magic = Encoding.ASCII.GetString(br.ReadBytes(8));
        if (magic != TrailerMagic || off <= 0 || off >= fs.Length) return -1;
        return off;
    }

    static bool ExtractWithProgress(string self, long payloadOffset, string buildId)
    {
        var form = new Form
        {
            Text = AppTitle,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(460, 90),
            MaximizeBox = false,
            MinimizeBox = false,
            ControlBox = false,
            Icon = Icon.ExtractAssociatedIcon(self),
        };
        var label = new Label { Text = "Preparing game files (first run only)...", Left = 12, Top = 14, Width = 436 };
        var bar = new ProgressBar { Left = 12, Top = 44, Width = 436, Height = 22, Minimum = 0, Maximum = 1000 };
        form.Controls.Add(label);
        form.Controls.Add(bar);

        Exception error = null;
        form.Shown += delegate
        {
            var t = new Thread(() =>
            {
                try
                {
                    int lastPermille = -1; string lastName = null;
                    Extract(self, payloadOffset, buildId, (frac, name) =>
                    {
                        int pm = Math.Max(0, Math.Min(1000, (int)(frac * 1000)));
                        if (pm == lastPermille && name == lastName) return;
                        lastPermille = pm; lastName = name;
                        form.BeginInvoke((Action)(() =>
                        {
                            bar.Value = pm;
                            label.Text = "Preparing game files (first run only): " + name;
                        }));
                    });
                }
                catch (Exception ex) { error = ex; }
                form.BeginInvoke((Action)(() => form.Close()));
            });
            t.IsBackground = true;
            t.Start();
        };
        Application.Run(form);

        if (error != null)
        {
            MessageBox.Show("Failed to unpack game files:\n\n" + error.Message, AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        return true;
    }

    // Pak: "PBPAK001", string buildId, int32 count, then per file: string relPath, int64 size, bytes.
    static void Extract(string self, long payloadOffset, string buildId, Action<double, string> progress)
    {
        if (Directory.Exists(GameDir)) Directory.Delete(GameDir, true);
        Directory.CreateDirectory(GameDir);

        using (var fs = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20))
        {
            fs.Position = payloadOffset;
            var br = new BinaryReader(fs);
            br.ReadBytes(8);
            br.ReadString();
            int count = br.ReadInt32();
            long total = fs.Length - payloadOffset;
            var buf = new byte[1 << 20];
            for (int i = 0; i < count; i++)
            {
                string rel = br.ReadString();
                long size = br.ReadInt64();
                if (rel.Contains("..") || Path.IsPathRooted(rel)) throw new InvalidDataException("Bad path in game data: " + rel);
                string dest = Path.Combine(GameDir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                progress((double)(fs.Position - payloadOffset) / total, rel);
                using (var outFs = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                {
                    long left = size;
                    while (left > 0)
                    {
                        int n = fs.Read(buf, 0, (int)Math.Min(buf.Length, left));
                        if (n <= 0) throw new EndOfStreamException("Game data is truncated.");
                        outFs.Write(buf, 0, n);
                        left -= n;
                        progress((double)(fs.Position - payloadOffset) / total, rel);
                    }
                }
            }
        }
        File.WriteAllText(Path.Combine(GameDir, "build.id"), buildId);
    }
}

class GameInfo
{
    public string Id, Title, Year, Iwad;
    public List<string> Files = new List<string>();
    public HashSet<string> Optional = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public Image Art;

    // games.txt: one game per line, tab separated: id, title, year, iwad, files (';' separated,
    // load order; a trailing '?' marks an optional file). Every game is listed, installed or not.
    public static List<GameInfo> Load(string path)
    {
        var list = new List<GameInfo>();
        foreach (var line in File.ReadAllLines(path, Encoding.UTF8))
        {
            var p = line.Split('\t');
            if (p.Length < 4) continue;
            var g = new GameInfo { Id = p[0], Title = p[1], Year = p[2], Iwad = p[3] };
            if (p.Length > 4)
                foreach (var raw in p[4].Split(';'))
                {
                    string f = raw.Trim();
                    if (f.Length == 0) continue;
                    if (f.EndsWith("?")) { f = f.TrimEnd('?'); g.Optional.Add(f); }
                    g.Files.Add(f);
                }
            g.Art = LoadResourceImage("art_" + g.Id + ".png");
            list.Add(g);
        }
        return list;
    }

    // A file from games.txt: in the unpacked game folder, else among the installed WADs, else null.
    public static string Resolve(string rel)
    {
        string p = Path.Combine(Stub.GameDir, rel);
        if (File.Exists(p)) return p;
        p = Path.Combine(Stub.InstallDir, rel);
        return File.Exists(p) ? p : null;
    }

    // The WAD files this game uses (IWAD first), as relative paths.
    public List<string> Wads
    {
        get
        {
            var l = new List<string> { Iwad };
            foreach (var f in Files)
                if (f.StartsWith("wads\\", StringComparison.OrdinalIgnoreCase) || f.StartsWith("iwads\\", StringComparison.OrdinalIgnoreCase)) l.Add(f);
            return l;
        }
    }

    public bool IsInstalled()
    {
        foreach (var f in Wads)
            if (!Optional.Contains(f) && Resolve(f) == null) return false;
        return true;
    }

    public static Image LoadResourceImage(string name)
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (s == null) return null;
            using (var img = Image.FromStream(s)) return new Bitmap(img);
        }
    }

    public string Caption { get { return Title + " (" + Year + ")"; } }
}

class LauncherForm : Form
{
    readonly List<GameInfo> games;
    readonly string[] extraArgs;
    readonly Image logo;
    int selected;
    int hover = -1;
    // F2 / L3+R3 on the selection screen: small menu with "Exit Game" and "Back".
    bool menuOpen;
    int menuSel;
    static readonly string[] MenuItems = { "Exit Game", "Back" };
    RectangleF[] menuRects = new RectangleF[0];
    Rectangle logoRect;
    Rectangle[] artRects, cardRects;
    Rectangle[] titleRects;
    static readonly DoomFont doomFont = DoomFont.Load();
    float titleScale = 2f, hintScale = 1f;
    const int TitleLines = 3;
    readonly Dictionary<int, Bitmap> scaledArt = new Dictionary<int, Bitmap>();
    bool[] installed;
    Size scaledFor;
    Bitmap scaledLogo;
    readonly System.Windows.Forms.Timer padTimer;
    Process game;

    static readonly Color Bg = Color.FromArgb(10, 8, 8);
    static readonly Color Accent = Color.FromArgb(220, 30, 20);
    static readonly Color TitleColor = Color.FromArgb(225, 220, 215);
    static readonly Color DimText = Color.FromArgb(140, 130, 125);

    public LauncherForm(List<GameInfo> games, string[] extraArgs)
    {
        this.games = games;
        this.extraArgs = extraArgs;
        logo = GameInfo.LoadResourceImage("art_logo.png");
        RefreshInstalled();

        Text = Stub.AppTitle;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = Bg;
        DoubleBuffered = true;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        KeyPreview = true;
        StartPosition = FormStartPosition.Manual;
        SetFullscreen(true);

        padTimer = new System.Windows.Forms.Timer { Interval = 16 };
        padTimer.Tick += delegate { PollPads(); };
        padTimer.Start();
    }

    bool fullscreen;

    // Fullscreen = borderless window covering the whole monitor (taskbar included).
    void SetFullscreen(bool on)
    {
        fullscreen = on;
        var scr = IsHandleCreated ? Screen.FromHandle(Handle) : Screen.PrimaryScreen;
        if (on)
        {
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Normal;
            Bounds = scr.Bounds;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            var wa = scr.WorkingArea;
            var size = new Size(Math.Min(1500, wa.Width * 88 / 100), Math.Min(1000, wa.Height * 90 / 100));
            Bounds = new Rectangle(wa.X + (wa.Width - size.Width) / 2, wa.Y + (wa.Height - size.Height) / 2, size.Width, size.Height);
        }
        DoLayout();
        Invalidate();
    }

    protected override void OnLoad(EventArgs e) { base.OnLoad(e); DoLayout(); }
    protected override void OnResize(EventArgs e) { base.OnResize(e); DoLayout(); Invalidate(); }

    // ---------------------------------------------------------------- layout

    void DoLayout()
    {
        int W = ClientSize.Width, H = ClientSize.Height;
        if (W <= 0 || H <= 0) return;
        int n = games.Count;
        int cols = n > 4 ? (n + 1) / 2 : n;
        int rows = (n + cols - 1) / cols;

        int margin = Math.Max(16, W / 50);
        int hintH = Math.Max(30, H / 22);
        int logoH = Math.Max(70, H / 6);
        int top = margin + logoH + margin / 2;
        int availW = W - margin * 2, availH = H - top - hintH - margin / 2;
        int gapX = Math.Max(14, W / 60), gapY = Math.Max(10, H / 60);

        // Card = art (2:3) + up to three lines of title text.
        // Text height in pixels: big enough to read, small enough for three lines under each card.
        // Text size follows the card width; the card size depends on the text block, so two passes.
        int fontH = doomFont != null ? doomFont.Height : 15;
        float fontPx = 22f;
        int titleH = 0, cw = 0, ch = 0;
        for (int pass = 0; pass < 2; pass++)
        {
            titleScale = fontPx / fontH;
            int lineH = (int)(fontH * titleScale) + (int)(4 * titleScale);
            titleH = lineH * TitleLines + 8;
            cw = (availW - gapX * (cols - 1)) / cols;
            int byH = (int)(((availH - gapY * (rows - 1)) / (float)rows - titleH) / 1.5f);
            cw = Math.Max(60, Math.Min(cw, byH));
            ch = (int)(cw * 1.5f);
            fontPx = Math.Max(14f, Math.Min(36f, cw / 11.5f));
        }
        hintScale = Math.Max(12f, hintH * 0.45f) / fontH;

        int gridW = cols * cw + (cols - 1) * gapX;
        int gridH = rows * (ch + titleH) + (rows - 1) * gapY;
        int x0 = (W - gridW) / 2;
        int y0 = top + Math.Max(0, (availH - gridH) / 2);

        artRects = new Rectangle[n]; titleRects = new Rectangle[n]; cardRects = new Rectangle[n];
        for (int i = 0; i < n; i++)
        {
            int r = i / cols, c = i % cols;
            // Center a short last row.
            int inRow = Math.Min(cols, n - r * cols);
            int rowX0 = x0 + (cols - inRow) * (cw + gapX) / 2;
            int x = rowX0 + c * (cw + gapX), y = y0 + r * (ch + titleH + gapY);
            artRects[i] = new Rectangle(x, y, cw, ch);
            titleRects[i] = new Rectangle(x - gapX / 2, y + ch + 4, cw + gapX, titleH - 4);
            cardRects[i] = new Rectangle(x, y, cw, ch + titleH);
        }

        if (logo != null)
        {
            int lh = logoH, lw = logo.Width * lh / logo.Height;
            if (lw > availW) { lw = availW; lh = logo.Height * lw / logo.Width; }
            logoRect = new Rectangle((W - lw) / 2, margin, lw, lh);
        }

        if (scaledFor != new Size(cw, ch))
        {
            foreach (var b in scaledArt.Values) b.Dispose();
            scaledArt.Clear();
            scaledFor = new Size(cw, ch);
            if (scaledLogo != null) { scaledLogo.Dispose(); scaledLogo = null; }
        }
    }

    void RefreshInstalled()
    {
        installed = new bool[games.Count];
        for (int i = 0; i < games.Count; i++) installed[i] = games[i].IsInstalled();
    }

    // Games whose WADs are missing: open the install window; afterwards redraw the cards.
    void ShowInstall(GameInfo g)
    {
        Sfx.Choose();
        comboHeld = true;
        using (var f = new InstallForm(g)) f.ShowDialog(this);
        RefreshInstalled();
        foreach (var b in scaledArt.Values) b.Dispose();
        scaledArt.Clear();
        prevPad = -1;
        Invalidate();
    }

    static readonly ColorMatrix GrayMatrix = new ColorMatrix(new float[][]
    {
        new float[] { 0.30f, 0.30f, 0.30f, 0, 0 },
        new float[] { 0.59f, 0.59f, 0.59f, 0, 0 },
        new float[] { 0.11f, 0.11f, 0.11f, 0, 0 },
        new float[] { 0, 0, 0, 1, 0 },
        new float[] { 0, 0, 0, 0, 1 },
    });

    Bitmap Scaled(Image src, int w, int h, bool gray = false)
    {
        var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.Black);
            // Cover-fit (crop the overflow) so every card has the same shape.
            float s = Math.Max(w / (float)src.Width, h / (float)src.Height);
            float dw = src.Width * s, dh = src.Height * s;
            if (!gray) g.DrawImage(src, (w - dw) / 2, (h - dh) / 2, dw, dh);
            else
                using (var ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(GrayMatrix);
                    var dest = new Rectangle((int)Math.Round((w - dw) / 2), (int)Math.Round((h - dh) / 2), (int)Math.Round(dw), (int)Math.Round(dh));
                    g.DrawImage(src, dest, 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia);
                }
        }
        return bmp;
    }

    // ---------------------------------------------------------------- painting

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        var rc = ClientRectangle;
        if (rc.Width <= 0 || rc.Height <= 0) return;
        using (var b = new LinearGradientBrush(rc, Color.FromArgb(28, 6, 4), Bg, LinearGradientMode.Vertical))
            e.Graphics.FillRectangle(b, rc);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (artRects == null) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        if (logo != null && logoRect.Width > 0)
        {
            if (scaledLogo == null || scaledLogo.Size != logoRect.Size)
            {
                if (scaledLogo != null) scaledLogo.Dispose();
                scaledLogo = new Bitmap(logoRect.Width, logoRect.Height);
                using (var lg = Graphics.FromImage(scaledLogo))
                {
                    lg.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    lg.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    lg.DrawImage(logo, 0, 0, logoRect.Width, logoRect.Height);
                }
            }
            g.DrawImageUnscaled(scaledLogo, logoRect.Location);
        }

        for (int i = 0; i < games.Count; i++)
        {
            var ar = artRects[i];
            bool sel = i == selected;
            if (sel)
            {
                // Red glow behind the selected card.
                for (int k = 6; k >= 1; k--)
                {
                    var gr = Rectangle.Inflate(ar, k * 2, k * 2);
                    using (var p = new Pen(Color.FromArgb(18 + (6 - k) * 10, Accent), 2f)) g.DrawRectangle(p, gr);
                }
            }
            Bitmap bmp;
            if (!scaledArt.TryGetValue(i, out bmp) && games[i].Art != null)
            {
                bmp = Scaled(games[i].Art, ar.Width, ar.Height, !installed[i]);
                scaledArt[i] = bmp;
            }
            if (bmp != null) g.DrawImageUnscaled(bmp, ar.Location);
            else using (var b = new SolidBrush(Color.FromArgb(40, 30, 30))) g.FillRectangle(b, ar);

            if (!sel)
                using (var dim = new SolidBrush(Color.FromArgb(i == hover ? 30 : 90, 0, 0, 0))) g.FillRectangle(dim, ar);

            if (!installed[i] && doomFont != null)
            {
                // "INSTALL" across the middle of a game whose WADs are not here yet.
                const string label = "INSTALL";
                float s = titleScale * 1.6f;
                float lw = doomFont.Measure(label, s);
                if (lw > ar.Width * 0.85f) { s *= ar.Width * 0.85f / lw; lw = doomFont.Measure(label, s); }
                float lh = doomFont.Height * s;
                float by = ar.Top + (ar.Height - lh) / 2f;
                using (var band = new SolidBrush(Color.FromArgb(170, 0, 0, 0)))
                    g.FillRectangle(band, ar.Left, by - lh * 0.45f, ar.Width, lh * 1.9f);
                doomFont.Draw(g, label, ar.Left + (ar.Width - lw) / 2f, by, s, sel || i == hover ? 1f : 0.8f);
            }

            using (var p = new Pen(sel ? Accent : Color.FromArgb(70, 60, 60), sel ? 3f : 1f)) g.DrawRectangle(p, ar);

            DrawCaption(g, games[i].Caption, titleRects[i], sel ? 1f : (i == hover ? 0.85f : 0.6f));
        }

        if (doomFont != null)
        {
            string hint = "Enter / (A)  Play     Arrows / D-Pad  Select     Esc  Quit     Menu: F2 or L3+R3";
            float hs = hintScale;
            float hw = doomFont.Measure(hint, hs);
            if (hw > ClientSize.Width * 0.96f) { hs *= ClientSize.Width * 0.96f / hw; hw = doomFont.Measure(hint, hs); }
            float hy = ClientSize.Height - doomFont.Height * hs * 2.2f;
            doomFont.Draw(g, hint, (ClientSize.Width - hw) / 2, hy, hs, 0.55f);
        }

        if (menuOpen) DrawMenu(g);
    }

    // ---------------------------------------------------------------- F2 menu

    void DrawMenu(Graphics g)
    {
        var rc = ClientRectangle;
        using (var dim = new SolidBrush(Color.FromArgb(200, 0, 0, 0))) g.FillRectangle(dim, rc);
        if (doomFont == null) return;

        // Items left-aligned with each other, the block centered on screen.
        float scale = Math.Max(2f, Math.Min(rc.Height / 320f, rc.Width * 0.5f / Math.Max(1f, doomFont.Measure("Exit Game", 1f))));
        float lineH = (doomFont.Height + 6) * scale;
        float widest = 0;
        foreach (var s in MenuItems) widest = Math.Max(widest, doomFont.Measure(s, scale));
        float x0 = (rc.Width - widest) / 2f;
        float y = (rc.Height - lineH * MenuItems.Length) / 2f;
        menuRects = new RectangleF[MenuItems.Length];
        for (int i = 0; i < MenuItems.Length; i++)
        {
            bool sel = i == menuSel;
            doomFont.Draw(g, MenuItems[i], x0, y, scale, sel ? 1f : 0.5f);
            float th = doomFont.Height * scale;
            if (sel)
            {
                // Red pointer to the left of the selected item.
                float ah = th * 0.8f, ax = x0 - th * 0.5f - ah * 0.7f, ay = y + (th - ah) / 2f;
                using (var b = new SolidBrush(Accent))
                    g.FillPolygon(b, new[] { new PointF(ax, ay), new PointF(ax + ah * 0.7f, ay + ah / 2f), new PointF(ax, ay + ah) });
            }
            menuRects[i] = new RectangleF(x0 - th * 2f, y - 3 * scale, widest + th * 2f, lineH);
            y += lineH;
        }
    }

    void OpenMenu() { menuOpen = true; menuSel = 0; Sfx.Choose(); Invalidate(); }
    void CloseMenu() { menuOpen = false; Sfx.Cursor(); Invalidate(); }

    void MenuMove(int d)
    {
        menuSel = (menuSel + d + MenuItems.Length) % MenuItems.Length;
        Sfx.Cursor();
        Invalidate();
    }

    void MenuActivate()
    {
        if (menuSel == 0) { Sfx.Choose(); Close(); }
        else CloseMenu();
    }

    int MenuHit(Point p)
    {
        for (int i = 0; i < menuRects.Length; i++) if (menuRects[i].Contains(p)) return i;
        return -1;
    }

    // Title under a card, in DOOM's menu font, centered, wrapped onto up to three lines.
    void DrawCaption(Graphics g, string text, Rectangle r, float brightness)
    {
        if (doomFont == null) return;
        float scale = titleScale;
        var lines = doomFont.Wrap(text, r.Width, scale, TitleLines);
        float widest = 0;
        foreach (var l in lines) widest = Math.Max(widest, doomFont.Measure(l, scale));
        if (widest > r.Width) scale *= r.Width / widest; // a single word too long: shrink to fit
        float lh = (doomFont.Height + 4) * scale;
        float y = r.Top;
        foreach (var l in lines)
        {
            float w = doomFont.Measure(l, scale);
            doomFont.Draw(g, l, r.Left + (r.Width - w) / 2, y, scale, brightness);
            y += lh;
        }
    }

    // ---------------------------------------------------------------- input

    int HitTest(Point p)
    {
        if (artRects == null) return -1;
        for (int i = 0; i < games.Count; i++)
            if (artRects[i].Contains(p) || titleRects[i].Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (menuOpen)
        {
            int m = MenuHit(e.Location);
            Cursor = m >= 0 ? Cursors.Hand : Cursors.Default;
            if (m >= 0 && m != menuSel) { menuSel = m; Sfx.Cursor(); Invalidate(); }
            return;
        }
        int h = HitTest(e.Location);
        Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
        if (h != hover)
        {
            hover = h;
            if (h >= 0 && h != selected) { selected = h; Sfx.Cursor(); }
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (menuOpen)
        {
            int m = MenuHit(e.Location);
            if (m >= 0) { menuSel = m; MenuActivate(); } else CloseMenu();
            return;
        }
        int h = HitTest(e.Location);
        if (h >= 0) { selected = h; Launch(games[h]); }
    }

    int Cols { get { int n = games.Count; return n > 4 ? (n + 1) / 2 : n; } }

    void MoveSel(int dx, int dy)
    {
        int n = games.Count, cols = Cols;
        int r = selected / cols, c = selected % cols;
        if (dx != 0) selected = (selected + dx + n) % n;
        if (dy != 0)
        {
            int rows = (n + cols - 1) / cols;
            r = (r + dy + rows) % rows;
            selected = Math.Min(n - 1, r * cols + c);
        }
        Sfx.Cursor();
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (menuOpen)
        {
            switch (keyData)
            {
                case Keys.Up: MenuMove(-1); return true;
                case Keys.Down: MenuMove(1); return true;
                case Keys.Enter: case Keys.Space: MenuActivate(); return true;
                case Keys.Escape: case Keys.F2: CloseMenu(); return true;
                case Keys.F11: case Keys.Alt | Keys.Enter: SetFullscreen(!fullscreen); return true;
            }
            return true;
        }
        switch (keyData)
        {
            case Keys.F2: OpenMenu(); return true;
            case Keys.Left: MoveSel(-1, 0); return true;
            case Keys.Right: MoveSel(1, 0); return true;
            case Keys.Up: MoveSel(0, -1); return true;
            case Keys.Down: MoveSel(0, 1); return true;
            case Keys.Enter: case Keys.Space: Launch(games[selected]); return true;
            case Keys.Escape: Close(); return true;
            case Keys.F11: case Keys.Alt | Keys.Enter: SetFullscreen(!fullscreen); return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---------------------------------------------------------------- controllers
    // Two sources are read every tick and merged:
    //  - XInput (Xbox pads and anything Steam presents as one)
    //  - winmm joystick API (DirectInput/HID pads: PlayStation, Switch Pro, generic)
    // On the selection screen they navigate; while a game runs the launcher watches
    // for L3+R3 and presses F2 in the game, which opens the launcher menu there.

    [StructLayout(LayoutKind.Sequential)]
    struct XInputGamepad { public ushort wButtons; public byte bLeftTrigger, bRightTrigger; public short sThumbLX, sThumbLY, sThumbRX, sThumbRY; }
    [StructLayout(LayoutKind.Sequential)]
    struct XInputState { public uint dwPacketNumber; public XInputGamepad Gamepad; }
    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern uint XInputGetState14(uint user, out XInputState state);
    [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern uint XInputGetState910(uint user, out XInputState state);
    static int xinputApi; // 0 = untried, 1 = 1_4, 2 = 9_1_0, -1 = none

    static bool GetXPad(uint i, out XInputState s)
    {
        s = new XInputState();
        try
        {
            if (xinputApi >= 0 && xinputApi != 2) { xinputApi = 1; return XInputGetState14(i, out s) == 0; }
        }
        catch (Exception) { xinputApi = 2; }
        try
        {
            if (xinputApi == 2) return XInputGetState910(i, out s) == 0;
        }
        catch (Exception) { xinputApi = -1; }
        return false;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct JOYINFOEX { public int dwSize, dwFlags, dwXpos, dwYpos, dwZpos, dwRpos, dwUpos, dwVpos, dwButtons, dwButtonNumber, dwPOV, dwReserved1, dwReserved2; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct JOYCAPSW
    {
        public ushort wMid, wPid;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname;
        public uint wXmin, wXmax, wYmin, wYmax, wZmin, wZmax, wNumButtons, wPeriodMin, wPeriodMax,
                    wRmin, wRmax, wUmin, wUmax, wVmin, wVmax, wCaps, wMaxAxes, wNumAxes, wMaxButtons;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szRegKey;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szOEMVxD;
    }
    [DllImport("winmm.dll")] static extern int joyGetPosEx(int id, ref JOYINFOEX ji);
    [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern int joyGetDevCapsW(IntPtr id, ref JOYCAPSW caps, int size);
    const int JOY_RETURNALL = 0xFF;

    // Per-device button layout (bit masks of dwButtons; button N = bit N-1).
    class WinmmPad { public int Id; public int Confirm, Start, L3, R3; }
    List<WinmmPad> winmmPads = new List<WinmmPad>();
    long nextWinmmScan;

    void ScanWinmmPads()
    {
        var list = new List<WinmmPad>();
        for (int id = 0; id < 16; id++)
        {
            var ji = new JOYINFOEX { dwSize = Marshal.SizeOf(typeof(JOYINFOEX)), dwFlags = JOY_RETURNALL };
            if (joyGetPosEx(id, ref ji) != 0) continue;
            var caps = new JOYCAPSW();
            ushort vid = 0;
            if (joyGetDevCapsW((IntPtr)id, ref caps, Marshal.SizeOf(typeof(JOYCAPSW))) == 0) vid = caps.wMid;
            var p = new WinmmPad { Id = id };
            if (vid == 0x054C || vid == 0x057E)
            {
                // PlayStation (Cross, Options, L3 = 11, R3 = 12) and Switch Pro (same numbering).
                p.Confirm = 1 << 1; p.Start = 1 << 9; p.L3 = 1 << 10; p.R3 = 1 << 11;
            }
            else
            {
                // Xbox / generic: A, Start, L3 = 9, R3 = 10.
                p.Confirm = 1 << 0; p.Start = 1 << 7; p.L3 = 1 << 8; p.R3 = 1 << 9;
            }
            list.Add(p);
        }
        winmmPads = list;
    }

    const int PadUp = 1, PadDown = 2, PadLeft = 4, PadRight = 8, PadConfirm = 0x10, PadCombo = 0x20;

    // Merged state of every connected controller: directions, confirm (A/Cross/Start), L3+R3 held.
    int ReadPads()
    {
        int st = 0;
        for (uint i = 0; i < 4; i++)
        {
            XInputState s;
            if (!GetXPad(i, out s)) continue;
            var gp = s.Gamepad;
            st |= gp.wButtons & 0xF;
            if (gp.sThumbLX < -16000) st |= PadLeft;
            if (gp.sThumbLX > 16000) st |= PadRight;
            if (gp.sThumbLY > 16000) st |= PadUp;
            if (gp.sThumbLY < -16000) st |= PadDown;
            if ((gp.wButtons & (0x1000 | 0x0010)) != 0) st |= PadConfirm;        // A, Start
            if ((gp.wButtons & 0x00C0) == 0x00C0) st |= PadCombo;                // L3 + R3
        }

        long now = Environment.TickCount;
        if (now >= nextWinmmScan) { ScanWinmmPads(); nextWinmmScan = now + 2000; }
        foreach (var p in winmmPads)
        {
            var ji = new JOYINFOEX { dwSize = Marshal.SizeOf(typeof(JOYINFOEX)), dwFlags = JOY_RETURNALL };
            if (joyGetPosEx(p.Id, ref ji) != 0) { nextWinmmScan = 0; continue; }
            int b = ji.dwButtons;
            if ((b & (p.Confirm | p.Start)) != 0) st |= PadConfirm;
            if ((b & p.L3) != 0 && (b & p.R3) != 0) st |= PadCombo;
            if (ji.dwXpos < 12000) st |= PadLeft;
            if (ji.dwXpos > 53000) st |= PadRight;
            if (ji.dwYpos < 12000) st |= PadUp;
            if (ji.dwYpos > 53000) st |= PadDown;
            int pov = ji.dwPOV & 0xFFFF;
            if (pov != 0xFFFF)
            {
                if (pov >= 31500 || pov <= 4500) st |= PadUp;
                if (pov >= 4500 && pov <= 13500) st |= PadRight;
                if (pov >= 13500 && pov <= 22500) st |= PadDown;
                if (pov >= 22500 && pov <= 31500) st |= PadLeft;
            }
        }
        return st;
    }

    int prevPad = -1;
    long repeatAt;

    void PollPads()
    {
        if (game != null) { WatchGamePad(); return; }
        if (!Visible || Form.ActiveForm != this) { prevPad = -1; return; }

        int st = ReadPads();
        // Ignore whatever is already held when the screen (re)appears.
        if (prevPad < 0) { prevPad = st; repeatAt = long.MaxValue; return; }

        int dirs = st & 0xF, prevDirs = prevPad & 0xF;
        long now = Environment.TickCount;
        bool fresh = dirs != 0 && dirs != prevDirs;
        if (fresh) repeatAt = now + 380;
        if (fresh || (dirs != 0 && now >= repeatAt))
        {
            if (!fresh) repeatAt = now + 140;
            if (menuOpen)
            {
                if ((dirs & PadUp) != 0) MenuMove(-1);
                else if ((dirs & PadDown) != 0) MenuMove(1);
            }
            else if ((dirs & PadLeft) != 0) MoveSel(-1, 0);
            else if ((dirs & PadRight) != 0) MoveSel(1, 0);
            else if ((dirs & PadUp) != 0) MoveSel(0, -1);
            else if ((dirs & PadDown) != 0) MoveSel(0, 1);
        }
        int pressed = st & ~prevPad;
        prevPad = st;
        if ((pressed & PadCombo) != 0) { if (menuOpen) CloseMenu(); else OpenMenu(); return; }
        if ((pressed & PadConfirm) != 0)
        {
            if (menuOpen) MenuActivate();
            else Launch(games[selected]);
        }
    }

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    bool comboHeld = true; // starts "held" so a combo still pressed from before doesn't fire

    // While a game runs: L3+R3 -> press F2 in the game (opens the launcher menu).
    void WatchGamePad()
    {
        bool combo = (ReadPads() & PadCombo) != 0;
        if (combo && !comboHeld)
        {
            uint pid;
            GetWindowThreadProcessId(GetForegroundWindow(), out pid);
            bool gameInFront = false;
            try { gameInFront = game != null && !game.HasExited && pid == (uint)game.Id; } catch { }
            if (gameInFront)
            {
                const uint SCANCODE = 0x8, KEYUP = 0x2;
                keybd_event(0x71, 0x3C, SCANCODE, UIntPtr.Zero);
                Thread.Sleep(40);
                keybd_event(0x71, 0x3C, SCANCODE | KEYUP, UIntPtr.Zero);
            }
        }
        comboHeld = combo;
    }

    // ---------------------------------------------------------------- launching

    static string Q(string s) { return "\"" + s + "\""; }
    static string LogPath { get { return Path.Combine(Stub.RootDir, "last-session.log"); } }

    // One time only (so later changes in GZDoom's video menu stick): fullscreen,
    // exclusive mode (Vulkan backend, GZDoom's default).
    static void ApplyDisplayDefaults()
    {
        string marker = Path.Combine(Stub.RootDir, "display-defaults-v1");
        if (File.Exists(marker)) return;
        Directory.CreateDirectory(Stub.RootDir);
        string ini = Path.Combine(Stub.RootDir, "gzdoom.ini");
        var want = new Dictionary<string, string> { { "vid_fullscreen", "true" }, { "vk_exclusivefullscreen", "true" } };
        var lines = File.Exists(ini) ? new List<string>(File.ReadAllLines(ini)) : new List<string>();
        int sec = lines.FindIndex(l => l.Trim().Equals("[GlobalSettings]", StringComparison.OrdinalIgnoreCase));
        if (sec < 0) { lines.Add("[GlobalSettings]"); sec = lines.Count - 1; }
        int end = sec + 1;
        while (end < lines.Count && !lines[end].TrimStart().StartsWith("[")) end++;
        foreach (var kv in want)
        {
            int at = -1;
            for (int i = sec + 1; i < end; i++)
                if (lines[i].StartsWith(kv.Key + "=", StringComparison.OrdinalIgnoreCase)) { at = i; break; }
            if (at >= 0) lines[at] = kv.Key + "=" + kv.Value;
            else { lines.Insert(sec + 1, kv.Key + "=" + kv.Value); end++; }
        }
        File.WriteAllLines(ini, lines);
        File.WriteAllText(marker, "applied");
    }

    void Launch(GameInfo g)
    {
        if (game != null) return;
        if (!g.IsInstalled()) { ShowInstall(g); return; }
        Sfx.Choose();
        string dir = Stub.GameDir;
        string saves = Path.Combine(Path.Combine(Stub.RootDir, "saves"), g.Id);
        Directory.CreateDirectory(saves);
        try { if (File.Exists(LogPath)) File.Delete(LogPath); } catch { }
        try { ApplyDisplayDefaults(); } catch { }

        var sb = new StringBuilder();
        sb.Append("-iwad ").Append(Q(GameInfo.Resolve(g.Iwad)));
        var files = new List<string>();
        foreach (var f in g.Files)
        {
            string p = GameInfo.Resolve(f);
            if (p != null) files.Add(p);   // only optional files can be missing here
        }
        if (files.Count > 0)
        {
            sb.Append(" -file");
            foreach (var f in files) sb.Append(' ').Append(Q(f));
        }
        sb.Append(" -config ").Append(Q(Path.Combine(Stub.RootDir, "gzdoom.ini")));
        sb.Append(" -savedir ").Append(Q(saves));
        // Skip the ENDOOM "press any key" text screen so quitting closes the game immediately.
        sb.Append(" +showendoom 0");
        // Always start fullscreen, like the launcher (Alt+Enter still toggles while playing).
        sb.Append(" +vid_fullscreen 1");
        sb.Append(" +logfile ").Append(Q(LogPath));
        foreach (var a in extraArgs) sb.Append(' ').Append(Q(a));

        var psi = new ProcessStartInfo(Path.Combine(dir, "gzdoom.exe"), sb.ToString())
        {
            WorkingDirectory = dir,
            UseShellExecute = false,
        };
        try
        {
            game = Process.Start(psi);
        }
        catch (Exception ex)
        {
            game = null;
            MessageBox.Show(this, "Could not start the game:\n\n" + ex.Message, Stub.AppTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        comboHeld = true;
        Hide();
        game.EnableRaisingEvents = true;
        game.Exited += delegate { BeginInvoke((Action)OnGameExited); };
        if (game.HasExited) BeginInvoke((Action)OnGameExited);
    }

    void OnGameExited()
    {
        if (game == null) return;
        int code = 0;
        try { code = game.ExitCode; } catch { }
        game.Dispose();
        game = null;

        bool backToMenu = code != 0; // after a crash, come back instead of vanishing
        try
        {
            using (var fs = new FileStream(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var sr = new StreamReader(fs))
                if (sr.ReadToEnd().Contains(Stub.ReturnMarker)) backToMenu = true;
        }
        catch { }

        if (!backToMenu) { Close(); return; }
        Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        TopMost = true; TopMost = false;
        Activate();
        prevPad = -1;
        Invalidate();
    }
}

// DOOM's menu font (GZDoom's doom.id BigUpper glyphs, tinted with GZDoom's "Red"
// ramp at build time), embedded as font.zip: one PNG per character, named by hex code.
class DoomFont
{
    readonly Dictionary<int, Bitmap> glyphs = new Dictionary<int, Bitmap>();
    public readonly int Height;   // cap height: what line spacing is based on
    const int Kerning = -1;
    // Glyph images share one baseline: each is "pad" pixels taller on top (accents)
    // and extends below the cap height for descenders, as DOOM's patch offsets place them.
    int pad = 0, cap = 15;
    readonly int spaceWidth;

    public static DoomFont Load()
    {
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("font.zip"))
            return s == null ? null : new DoomFont(s);
    }

    DoomFont(Stream s)
    {
        using (var zip = new System.IO.Compression.ZipArchive(s, System.IO.Compression.ZipArchiveMode.Read))
            foreach (var e in zip.Entries)
            {
                if (e.Name.Equals("metrics.txt", StringComparison.OrdinalIgnoreCase))
                {
                    using (var r = new StreamReader(e.Open()))
                        foreach (var line in r.ReadToEnd().Split((char)10))
                        {
                            var kv = line.Trim().Split(' ');
                            if (kv.Length == 2 && kv[0] == "pad") int.TryParse(kv[1], out pad);
                            if (kv.Length == 2 && kv[0] == "cap") int.TryParse(kv[1], out cap);
                        }
                    continue;
                }
                int code;
                if (!e.Name.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) continue;
                if (!int.TryParse(Path.GetFileNameWithoutExtension(e.Name), System.Globalization.NumberStyles.HexNumber, null, out code)) continue;
                using (var es = e.Open()) using (var ms = new MemoryStream())
                {
                    es.CopyTo(ms); ms.Position = 0;
                    using (var img = Image.FromStream(ms)) glyphs[code] = new Bitmap(img);
                }
            }
        Height = Math.Max(1, cap);
        Bitmap n;
        spaceWidth = glyphs.TryGetValue('N', out n) ? Math.Max(4, n.Width / 2) : 6;
    }

    Bitmap Glyph(char c)
    {
        Bitmap b;
        if (glyphs.TryGetValue(c, out b)) return b;
        if (glyphs.TryGetValue(char.ToUpperInvariant(c), out b)) return b;
        return null;
    }

    public float Measure(string s, float scale)
    {
        float w = 0;
        foreach (char c in s)
        {
            var g = Glyph(c);
            w += (g != null ? g.Width + Kerning : spaceWidth) * scale;
        }
        return Math.Max(0, w);
    }

    public void Draw(Graphics g, string s, float x, float y, float scale, float brightness)
    {
        var oldI = g.InterpolationMode; var oldP = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        using (var ia = new System.Drawing.Imaging.ImageAttributes())
        {
            float b = brightness;
            ia.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(new[]
            {
                new float[] { b, 0, 0, 0, 0 }, new float[] { 0, b, 0, 0, 0 }, new float[] { 0, 0, b, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 },
            }));
            foreach (char c in s)
            {
                var gl = Glyph(c);
                if (gl == null) { x += spaceWidth * scale; continue; }
                var dest = new Rectangle((int)Math.Round(x), (int)Math.Round(y - pad * scale), (int)Math.Round(gl.Width * scale), (int)Math.Round(gl.Height * scale));
                g.DrawImage(gl, dest, 0, 0, gl.Width, gl.Height, GraphicsUnit.Pixel, ia);
                x += (gl.Width + Kerning) * scale;
            }
        }
        g.InterpolationMode = oldI; g.PixelOffsetMode = oldP;
    }

    // Greedy word wrap; the last allowed line gets whatever is left.
    public List<string> Wrap(string s, float maxWidth, float scale, int maxLines)
    {
        var lines = new List<string>();
        string cur = "";
        foreach (var word in s.Split(' '))
        {
            string trial = cur.Length == 0 ? word : cur + " " + word;
            if (cur.Length > 0 && Measure(trial, scale) > maxWidth && lines.Count < maxLines - 1) { lines.Add(cur); cur = word; }
            else cur = trial;
        }
        if (cur.Length > 0) lines.Add(cur);
        return lines;
    }
}

// Project Brutality's own menu sounds (menu/cursor and menu/choose), embedded as WAV.
static class Sfx
{
    static System.Media.SoundPlayer cursor, choose;

    static System.Media.SoundPlayer LoadWav(string name)
    {
        try
        {
            var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (s == null) return null;
            var p = new System.Media.SoundPlayer(s);
            p.Load();
            return p;
        }
        catch { return null; }
    }

    static void Play(ref System.Media.SoundPlayer p, string name)
    {
        if (p == null) p = LoadWav(name);
        try { if (p != null) p.Play(); } catch { }
    }

    public static void Cursor() { Play(ref cursor, "snd_mousehover.wav"); }
    public static void Choose() { Play(ref choose, "snd_select.wav"); }
}
