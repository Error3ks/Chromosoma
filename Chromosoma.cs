using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.IO;
using System.Windows.Forms;
using MediaPlayer = System.Windows.Media.MediaPlayer;
using Color = System.Drawing.Color;

sealed class Track
{
    public string Path, Title, Artist;
    public override string ToString() { return String.IsNullOrWhiteSpace(Artist) ? Title : Title + "  ·  " + Artist; }
}

sealed class Player : Form
{
    static readonly Color Ink = Color.FromArgb(15, 15, 18);
    static readonly Color PanelColor = Color.FromArgb(33, 31, 40);
    static readonly Color Accent = Color.FromArgb(193, 165, 255);
    readonly MediaPlayer player = new MediaPlayer();
    readonly ListBox queue = new ListBox();
    readonly Label title = new Label(), artist = new Label(), timing = new Label();
    readonly Slider seek = new Slider(), volume = new Slider();
    readonly Timer timer = new Timer();
    readonly PlayerButton play;
    readonly Panel empty = new Panel();
    readonly Label trackCount = new Label();
    readonly string libraryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Chromosoma", "queue.txt");
    int current = -1;
    bool playing, opened, updatingSlider;

    public Player(string[] paths)
    {
        Text = "ХРОМОСОМА";
        BackColor = Ink; ForeColor = Color.WhiteSmoke;
        Font = new Font("Segoe UI", 11);
        ClientSize = new Size(980, 635);
        MinimumSize = new Size(760, 505); StartPosition = FormStartPosition.CenterScreen;
        AllowDrop = true;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, Margin = Padding.Empty };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 213));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
        Controls.Add(layout);

        var sidebar = new Panel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(21, 20, 26), Margin = Padding.Empty };
        layout.Controls.Add(sidebar, 0, 0);
        var brand = new Label { Text = "ХРОМОСОМА", ForeColor = Accent, Font = new Font("Segoe UI", 15, FontStyle.Bold), Location = new Point(18, 20), Size = new Size(184, 39), TextAlign = ContentAlignment.MiddleLeft };
        sidebar.Controls.Add(brand);
        trackCount.ForeColor = Color.FromArgb(188, 183, 199);
        trackCount.Location = new Point(20, 81);
        trackCount.Size = new Size(177, 28);
        sidebar.Controls.Add(trackCount);
        var content = new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(25, 20, 25, 14), ColumnCount = 1, RowCount = 3 };
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 166));
        content.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));
        content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(content, 1, 0);

        var hero = new Cover { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var heading = new Label { Text = "Моя музыка", AutoSize = true, BackColor = Color.Transparent, Font = new Font("Segoe UI", 27, FontStyle.Bold), Location = new Point(23, 42) };
        var subtitle = new Label { Text = "Локальные треки", AutoSize = true, ForeColor = Color.FromArgb(226, 216, 246), BackColor = Color.Transparent, Font = new Font("Segoe UI", 11), Location = new Point(27, 103) };
        hero.Controls.AddRange(new Control[] { heading, subtitle });
        content.Controls.Add(hero, 0, 0);

        var toolbar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 171));
        var queueTitle = new Label();
        SetupLabel(queueTitle, "Очередь", 15, Color.WhiteSmoke);
        queueTitle.Font = new Font("Segoe UI", 15, FontStyle.Bold);
        toolbar.Controls.Add(queueTitle, 0, 0);
        var add = Button("Добавить файлы", AddFiles, 165);
        add.Anchor = AnchorStyles.Right; add.Icon = ButtonIcon.Add;
        add.BackColor = Accent; add.ForeColor = Ink;
        add.FlatAppearance.MouseOverBackColor = Color.FromArgb(218, 198, 255);
        toolbar.Controls.Add(add, 1, 0);
        content.Controls.Add(toolbar, 0, 1);

        var queueArea = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        queue.Dock = DockStyle.Fill; queue.BackColor = Ink; queue.ForeColor = Color.WhiteSmoke;
        queue.BorderStyle = BorderStyle.None; queue.IntegralHeight = false; queue.ItemHeight = 52; queue.DrawMode = DrawMode.OwnerDrawFixed;
        queue.DrawItem += DrawTrack;
        queue.DoubleClick += delegate { if (queue.SelectedIndex >= 0) Start(queue.SelectedIndex); };
        queue.KeyDown += delegate(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter && queue.SelectedIndex >= 0) { Start(queue.SelectedIndex); e.Handled = true; }
        };
        queueArea.Controls.Add(queue);
        empty.Dock = DockStyle.Fill; empty.BackColor = Color.FromArgb(24, 23, 30);
        var emptyLabel = new Label { Text = "Очередь пуста\r\nПеретащи сюда музыку или добавь файлы", Dock = DockStyle.Fill, ForeColor = Color.FromArgb(188, 183, 199), TextAlign = ContentAlignment.MiddleCenter };
        empty.Controls.Add(emptyLabel);
        queueArea.Controls.Add(empty);
        empty.BringToFront();
        content.Controls.Add(queueArea, 0, 2);

        var bottom = new TableLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.FromArgb(21, 20, 26), ColumnCount = 3, RowCount = 2, Margin = Padding.Empty, Padding = new Padding(17, 10, 17, 9) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 30));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 18));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 65));
        bottom.RowStyles.Add(new RowStyle(SizeType.Percent, 35));
        layout.Controls.Add(bottom, 0, 1);
        layout.SetColumnSpan(bottom, 2);

        var now = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Margin = Padding.Empty };
        now.RowStyles.Add(new RowStyle(SizeType.Percent, 56));
        now.RowStyles.Add(new RowStyle(SizeType.Percent, 44));
        SetupLabel(title, "Выбери трек", 13, Color.WhiteSmoke);
        title.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        SetupLabel(artist, "", 9, Color.FromArgb(188, 183, 199));
        now.Controls.Add(title, 0, 0); now.Controls.Add(artist, 0, 1);
        bottom.Controls.Add(now, 0, 0);
        bottom.SetRowSpan(now, 2);

        var transport = new FlowLayoutPanel { AutoSize = true, Anchor = AnchorStyles.None, WrapContents = false, Margin = Padding.Empty };
        var previous = Button("", delegate { StepTrack(-1); }, 40);
        previous.Icon = ButtonIcon.Previous; previous.Quiet = true; previous.Height = 46;
        previous.AccessibleName = "Предыдущий трек";
        transport.Controls.Add(previous);
        play = Button("", Toggle, 46);
        play.Icon = ButtonIcon.Play; play.Height = 46;
        play.AccessibleName = "Воспроизвести";
        play.BackColor = Accent; play.ForeColor = Ink;
        play.FlatAppearance.MouseOverBackColor = Color.FromArgb(218, 198, 255);
        transport.Controls.Add(play);
        var next = Button("", delegate { StepTrack(1); }, 40);
        next.Icon = ButtonIcon.Next; next.Quiet = true; next.Height = 46;
        next.AccessibleName = "Следующий трек";
        transport.Controls.Add(next);
        bottom.Controls.Add(transport, 1, 0);

        var progress = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        progress.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        progress.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 91));
        seek.Dock = DockStyle.Fill; seek.Enabled = false; seek.Maximum = 1000; seek.AccessibleName = "Позиция воспроизведения";
        seek.ValueChanged += delegate {
            if (updatingSlider || !opened || !player.NaturalDuration.HasTimeSpan) return;
            player.Position = TimeSpan.FromSeconds(player.NaturalDuration.TimeSpan.TotalSeconds * seek.Value / seek.Maximum);
        };
        progress.Controls.Add(seek, 0, 0);
        SetupLabel(timing, "0:00 / 0:00", 9, Color.FromArgb(188, 183, 199));
        timing.TextAlign = ContentAlignment.MiddleRight;
        progress.Controls.Add(timing, 1, 0);
        bottom.Controls.Add(progress, 1, 1);

        var sound = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, Padding = new Padding(20, 8, 0, 3), Margin = Padding.Empty };
        sound.RowStyles.Add(new RowStyle(SizeType.Percent, 52));
        sound.RowStyles.Add(new RowStyle(SizeType.Percent, 48));
        var volumeLabel = new Label();
        SetupLabel(volumeLabel, "Громкость", 9, Color.FromArgb(188, 183, 199));
        sound.Controls.Add(volumeLabel, 0, 0);
        volume.Dock = DockStyle.Fill; volume.Maximum = 100; volume.Value = 75; volume.AccessibleName = "Громкость";
        player.Volume = 0.75;
        volume.ValueChanged += delegate { player.Volume = volume.Value / 100.0; };
        sound.Controls.Add(volume, 0, 1);
        bottom.Controls.Add(sound, 2, 0);
        bottom.SetRowSpan(sound, 2);

        queue.AllowDrop = true;
        foreach (Control target in new Control[] { this, queue, empty, emptyLabel, hero, heading, subtitle })
        {
            target.AllowDrop = true;
            target.DragEnter += delegate(object sender, DragEventArgs e) {
                if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy;
            };
            target.DragDrop += delegate(object sender, DragEventArgs e) {
                var files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files != null) AddToLibrary(files);
            };
        }

        player.MediaOpened += delegate { opened = true; if (!playing) player.Pause(); RefreshSeek(); };
        player.MediaEnded += delegate { StepTrack(1); };
        player.MediaFailed += delegate {
            playing = opened = false;
            artist.Text = "Windows не смогла воспроизвести этот файл";
            Changed();
        };
        timer.Interval = 250;
        timer.Tick += delegate { RefreshSeek(); };
        timer.Start();
        FormClosed += delegate { timer.Stop(); player.Close(); };
        try { if (File.Exists(libraryPath)) Append(File.ReadAllLines(libraryPath)); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        AddToLibrary(paths);
    }

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1;
        if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
        int caption = ColorTranslator.ToWin32(Ink);
        DwmSetWindowAttribute(Handle, 35, ref caption, sizeof(int));
    }

    void DrawTrack(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        bool active = e.Index == current;
        var bounds = e.Bounds;
        using (var fill = new SolidBrush(selected ? Color.FromArgb(42, 35, 57) : Ink))
            e.Graphics.FillRectangle(fill, bounds);
        var track = (Track)queue.Items[e.Index];
        var flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, active && playing ? "♪" : (e.Index + 1).ToString(), e.Font,
            new Rectangle(bounds.X + 12, bounds.Y, 35, bounds.Height), active ? Accent : Color.Silver, flags);
        int titleWidth = Math.Max(80, (bounds.Width - 54) * 2 / 3);
        TextRenderer.DrawText(e.Graphics, track.Title, e.Font, new Rectangle(bounds.X + 48, bounds.Y, titleWidth, bounds.Height),
            active ? Accent : Color.WhiteSmoke, flags);
        TextRenderer.DrawText(e.Graphics, track.Artist ?? "", e.Font,
            new Rectangle(bounds.X + 48 + titleWidth, bounds.Y, Math.Max(0, bounds.Width - 60 - titleWidth), bounds.Height), Color.Silver, flags);
        using (var line = new Pen(PanelColor))
            e.Graphics.DrawLine(line, bounds.X + 10, bounds.Bottom - 1, bounds.Right - 10, bounds.Bottom - 1);
        if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
    }

    sealed class Cover : Panel
    {
        public Cover() { DoubleBuffered = true; }
        protected override void OnPaintBackground(PaintEventArgs e)
        {
            if (Width < 1 || Height < 1) return;
            using (var gradient = new LinearGradientBrush(ClientRectangle, Color.FromArgb(38, 24, 64), Color.FromArgb(93, 47, 150), 8f))
                e.Graphics.FillRectangle(gradient, ClientRectangle);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.TranslateTransform(Width - 106, 81);
            e.Graphics.RotateTransform(-25);
            for (int ring = 0; ring < 10; ring++)
            {
                int width = 58 + ring * 18, height = 120 + ring * 13;
                using (var line = new Pen(Color.FromArgb(180 - 12 * ring, 215, 187, 255), ring < 3 ? 2.1f : 1.15f))
                    e.Graphics.DrawEllipse(line, -width / 2, -height / 2, width, height);
            }
            e.Graphics.ResetTransform();
        }
    }

    sealed class Slider : Control
    {
        int value;
        public int Maximum { get; set; }
        public event EventHandler ValueChanged;
        public int Value
        {
            get { return value; }
            set
            {
                int next = Math.Max(0, Math.Min(Maximum, value));
                if (next == this.value) return;
                this.value = next;
                Invalidate();
                var changed = ValueChanged;
                if (changed != null) changed(this, EventArgs.Empty);
            }
        }
        public Slider()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.Selectable, true);
            TabStop = true;
            Cursor = Cursors.Hand;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Width < 16 || Maximum == 0) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            int middle = Height / 2, thumb = 7 + (Width - 14) * Value / Maximum;
            using (var rail = new Pen(Color.FromArgb(63, 59, 74), 3))
                e.Graphics.DrawLine(rail, 7, middle, Width - 7, middle);
            if (!Enabled) return;
            using (var fill = new Pen(Accent, 3))
                e.Graphics.DrawLine(fill, 7, middle, thumb, middle);
            using (var handle = new SolidBrush(Accent))
                e.Graphics.FillEllipse(handle, thumb - 4, middle - 4, 8, 8);
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics, ClientRectangle);
        }
        void PointToValue(int x) { Value = (int)Math.Round((x - 7d) * Maximum / Math.Max(1, Width - 14)); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus(); Capture = true; PointToValue(e.X);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && e.Button == MouseButtons.Left) PointToValue(e.X);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && Capture) { PointToValue(e.X); Capture = false; }
        }
        protected override bool IsInputKey(Keys key)
        {
            return key == Keys.Left || key == Keys.Right || base.IsInputKey(key);
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left) Value -= Math.Max(1, Maximum / 25);
            if (e.KeyCode == Keys.Right) Value += Math.Max(1, Maximum / 25);
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
    }

    static void SetupLabel(Label label, string text, float size, Color color)
    {
        label.Text = text; label.ForeColor = color; label.Font = new Font("Segoe UI", size);
        label.Dock = DockStyle.Fill; label.AutoEllipsis = true; label.TextAlign = ContentAlignment.MiddleLeft;
    }
    static PlayerButton Button(string text, Action action, int width)
    {
        var button = new PlayerButton { Text = text, Width = width, Height = 38, Margin = new Padding(3, 0, 3, 0), FlatStyle = FlatStyle.Flat, BackColor = PanelColor, ForeColor = Color.WhiteSmoke };
        button.FlatAppearance.BorderSize = 0; button.Cursor = Cursors.Hand;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(52, 47, 66);
        button.Click += delegate { action(); };
        return button;
    }
    enum ButtonIcon { None, Play, Pause, Previous, Next, Add }

    sealed class PlayerButton : Button
    {
        public ButtonIcon Icon { get; set; }
        public bool Quiet { get; set; }
        bool hovered, pressed;

        public PlayerButton() { DoubleBuffered = true; }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) pressed = true; Invalidate(); }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (!Capture) { pressed = false; Invalidate(); }
        }
        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var graphics = e.Graphics;
            var surface = Parent == null ? Ink : Parent.BackColor;
            graphics.Clear(surface);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new RectangleF(1, 1, Width - 2, Height - 2);
            var background = Quiet && !hovered ? surface : hovered ? FlatAppearance.MouseOverBackColor : BackColor;
            if (pressed && hovered) background = ControlPaint.Dark(background, 0.14f);
            using (var shape = new GraphicsPath())
            {
                float diameter = Math.Min(bounds.Height, bounds.Width);
                if (Icon == ButtonIcon.Play || Icon == ButtonIcon.Pause) shape.AddEllipse(bounds);
                else
                {
                    shape.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
                    shape.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
                    shape.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
                    shape.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
                    shape.CloseFigure();
                }
                using (var brush = new SolidBrush(background)) graphics.FillPath(brush, shape);
                if (Focused && ShowFocusCues)
                    using (var border = new Pen(Quiet ? Accent : ControlPaint.Dark(background, 0.55f), 1.3f))
                        graphics.DrawPath(border, shape);
            }
            var color = Enabled ? ForeColor : Color.Gray;
            int center = Width / 2;
            if (Text.Length > 0)
            {
                var labelFont = Font;
                var textSize = TextRenderer.MeasureText(graphics, Text, labelFont, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                int gap = Icon == ButtonIcon.None ? 0 : 24;
                int left = (Width - textSize.Width - gap) / 2;
                var textBounds = new Rectangle(left + gap, 0, Math.Max(0, Width - left - gap - 5), Height);
                TextRenderer.DrawText(graphics, Text, labelFont, textBounds, color,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                center = left + 8;
            }
            if (Icon != ButtonIcon.None) DrawIcon(graphics, color, center, Height / 2);
        }

        void DrawIcon(Graphics graphics, Color color, int x, int y)
        {
            using (var brush = new SolidBrush(color))
            using (var pen = new Pen(color, 1.65f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                switch (Icon)
                {
                    case ButtonIcon.Play:
                        graphics.FillPolygon(brush, new[] { new Point(x - 5, y - 9), new Point(x - 5, y + 9), new Point(x + 10, y) });
                        break;
                    case ButtonIcon.Pause:
                        graphics.FillRectangle(brush, x - 6, y - 8, 4, 16);
                        graphics.FillRectangle(brush, x + 2, y - 8, 4, 16);
                        break;
                    case ButtonIcon.Previous:
                    case ButtonIcon.Next:
                        int direction = Icon == ButtonIcon.Next ? 1 : -1;
                        graphics.FillPolygon(brush, new[] { new Point(x - direction * 7, y - 7), new Point(x - direction * 7, y + 7), new Point(x + direction * 3, y) });
                        graphics.DrawLine(pen, x + direction * 6, y - 6, x + direction * 6, y + 6);
                        break;
                    case ButtonIcon.Add:
                        graphics.DrawLine(pen, x - 5, y, x + 5, y);
                        graphics.DrawLine(pen, x, y - 5, x, y + 5);
                        break;
                }
            }
        }
    }

    void AddFiles()
    {
        using (var dialog = new OpenFileDialog { Multiselect = true, Title = "Добавить музыку", Filter = "Музыка|*.mp3;*.flac;*.wav;*.m4a;*.aac;*.wma" })
            if (dialog.ShowDialog(this) == DialogResult.OK) AddToLibrary(dialog.FileNames);
    }
    void AddToLibrary(IEnumerable<string> paths)
    {
        int previousCount = queue.Items.Count;
        Append(paths);
        if (previousCount == queue.Items.Count) return;

        string pending = libraryPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(libraryPath));
            var files = new List<string>();
            foreach (Track track in queue.Items) files.Add(track.Path);
            File.WriteAllLines(pending, files);
            if (File.Exists(libraryPath)) File.Replace(pending, libraryPath, null);
            else File.Move(pending, libraryPath);
        }
        catch (IOException) { ShowSaveError(); }
        catch (UnauthorizedAccessException) { ShowSaveError(); }
        finally
        {
            try { File.Delete(pending); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    void ShowSaveError()
    {
        MessageBox.Show(this, "Треки доступны в этом окне, но очередь не удалось сохранить на диске.", Text,
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    void Append(IEnumerable<string> paths)
    {
        var existing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Track item in queue.Items) existing.Add(item.Path);
        object shell = null;
        try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); }
        catch (Exception) { }
        foreach (string path in paths)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (!File.Exists(path) || Array.IndexOf(new[] { ".mp3", ".flac", ".wav", ".m4a", ".aac", ".wma" }, ext) < 0) continue;
            var track = new Track { Path = Path.GetFullPath(path), Title = Path.GetFileNameWithoutExtension(path) };
            if (!existing.Add(track.Path)) continue;
            if (shell != null)
            {
                try
                {
                    dynamic folder = ((dynamic)shell).NameSpace(Path.GetDirectoryName(track.Path));
                    dynamic file = folder.ParseName(Path.GetFileName(track.Path));
                    string name = file.ExtendedProperty("System.Title") as string;
                    if (!String.IsNullOrWhiteSpace(name)) track.Title = name;
                    object value = file.ExtendedProperty("System.Music.Artist");
                    var names = value as string[];
                    track.Artist = names == null ? value as string : String.Join(", ", names);
                }
                catch (Exception) { }
            }
            queue.Items.Add(track);
        }
        empty.Visible = queue.Items.Count == 0;
        queue.Visible = queue.Items.Count > 0;
        trackCount.Text = "Треков: " + queue.Items.Count;
        if (queue.SelectedIndex < 0 && queue.Items.Count > 0) queue.SelectedIndex = 0;
    }
    void Start(int index)
    {
        current = index; queue.SelectedIndex = index; opened = false; playing = true;
        var track = (Track)queue.Items[index];
        title.Text = track.Title; artist.Text = track.Artist ?? "";
        player.Close(); player.Open(new Uri(track.Path)); player.Play();
        Changed();
    }
    void StepTrack(int step)
    {
        if (queue.Items.Count == 0) return;
        int next = current + step;
        if (next >= queue.Items.Count)
        {
            player.Stop(); playing = false; Changed();
            return;
        }
        Start(Math.Max(0, next));
    }
    void Toggle()
    {
        if (current < 0 || queue.SelectedIndex != current || !opened)
        {
            if (queue.SelectedIndex >= 0) Start(queue.SelectedIndex);
            return;
        }
        playing = !playing;
        if (playing) player.Play(); else player.Pause();
        Changed();
    }
    void Changed() { play.Icon = playing ? ButtonIcon.Pause : ButtonIcon.Play; play.Invalidate(); play.AccessibleName = playing ? "Пауза" : "Воспроизвести"; queue.Invalidate(); RefreshSeek(); }
    static string TimeText(TimeSpan time) { return ((int)time.TotalMinutes) + ":" + time.Seconds.ToString("00"); }
    void RefreshSeek()
    {
        seek.Enabled = opened && player.NaturalDuration.HasTimeSpan;
        var length = seek.Enabled ? player.NaturalDuration.TimeSpan : TimeSpan.Zero;
        var position = opened ? player.Position : TimeSpan.Zero;
        timing.Text = TimeText(position) + " / " + TimeText(length);
        if (seek.Capture) return;
        updatingSlider = true;
        seek.Value = length.TotalSeconds <= 0 ? 0 : Math.Max(0, Math.Min(seek.Maximum, (int)(position.TotalSeconds / length.TotalSeconds * seek.Maximum)));
        updatingSlider = false;
    }
    [STAThread] static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        new System.Windows.Threading.DispatcherSynchronizationContext().GetType();
        Application.Run(new Player(args));
    }
}







