using GeoScan.Core;
using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using System.Collections.Generic;

partial class Fauna : Form {
  internal bool embedded=false;
  readonly Health health=new Health();
  static string[] ids =
      ("cow sheep pig chicken horse wolf cat bee turtle panda rabbit goat " +
       "donkey fox llama parrot axolotl armadillo camel frog ocelot " +
       "mooshroom mule polar_bear sniffer")
          .Split(' ');
  static string[] names =
      ("Vaca|Ovelha|Porco|Galinha|Cavalo|Lobo|Gato|Abelha|Tartaruga|Panda|" +
       "Coelho|Cabra|Burro|Raposa|Lhama|Papagaio|Axolote|Tatu|Camelo|Sapo|" +
       "Jaguatirica|Coguvaca|Mula|Urso polar|Farejador")
          .Split('|');
  string pref = Path.Combine(
      Session.DataRoot,
      Session.Replay?"GeoScanReplay":"GeoScanFauna", "animais.txt");
  CheckedListBox list = new CheckedListBox();
  EngineClient engine;
  Process reader;
  string frame = "", status = "Localizando jogador…";
  DateTime last;
  Color mint = Color.FromArgb(89, 243, 197);
  Button Btn(string title, int x, int y, int w, Action action) {
    var b = new Button { Text = title,
                         Left = x,
                         Top = y,
                         Width = w,
                         Height = 29,
                         FlatStyle = FlatStyle.Flat,
                         BackColor = Color.FromArgb(24, 54, 62) };
    b.FlatAppearance.BorderSize = 0;
    b.Click += (s, e) => action();
    Controls.Add(b);
    return b;
  }
  class DarkMenu : ToolStripSystemRenderer {
    protected override void
    OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
      using (var b =
                 new SolidBrush(e.Item.Selected ? Color.FromArgb(38, 83, 88)
                                                : Color.FromArgb(10, 23, 29)))
          e.Graphics.FillRectangle(b, new Rectangle(Point.Empty, e.Item.Size));
    }
  }
  ComboBox search = new ComboBox();
  class Spot {
    public double X, Y, Z;
    public DateTime Seen, Close;
    public int Kind;
    public double Distance(double x, double y, double z) {
      return new Target("animal",X,Y,Z).Distance(x,y,z);
    }
  }
  Dictionary<int, Spot> memory = new Dictionary<int, Spot>();
  readonly Dictionary<string, Spot> sightings = new Dictionary<string, Spot>();
  void Remember(string line) {
    var parts = line.Split('|');
    var v = parts[0].Split(',');
    double x = N(v[0]), y = N(v[1]), z = N(v[2]);
    foreach (var part in parts.Skip(1)) {
      var a = part.Split(',');
      int i = Array.IndexOf(ids, a[0]);
      if (i < 0)
        continue;
      string key = a[0] + "/" + (a.Length > 4 ? a[4] : part);
      var pt = new Spot { Kind = i, X = N(a[1]), Y = N(a[2]), Z = N(a[3]),
                          Seen = last };
      if (pt.Distance(x, y, z) <= 8)
        pt.Close = last;
      sightings[key] = pt;
    }
    memory.Clear();
    foreach (var pair in sightings.ToArray()) {
      Spot pt = pair.Value;
      double d = pt.Distance(x, y, z);
      if (d <= 8)
        pt.Close = last;
      double age = (last - pt.Seen).TotalSeconds;
      // Keep a brief grace period for missed samples near a target.
      if (age >= 600 || (age >= 2 && pt.Close >= pt.Seen)) {
        sightings.Remove(pair.Key);
        continue;
      }
      Spot best;
      if (!memory.TryGetValue(pt.Kind, out best) ||
          (pt.Seen == last && best.Seen != last) ||
          ((pt.Seen == last) == (best.Seen == last) &&
           d < best.Distance(x, y, z)))
        memory[pt.Kind] = pt;
    }
  }

  static PointF Relative(double dx, double dz, double r) {
    double scale = 86 / Math.Max(96, Math.Sqrt(dx * dx + dz * dz));
    double a=Target.Bearing(dx,dz,r);
    double radius=Math.Sqrt(dx*dx+dz*dz)*scale;
    return new PointF((float)(104+radius*Math.Sin(a)),(float)(161-radius*Math.Cos(a)));
  }
  public Fauna() {
    Text = "GeoScan  /  Fauna";
    Font = new Font("Segoe UI", 9);
    BackColor = Color.FromArgb(10, 23, 29);
    ForeColor = Color.White;
    ClientSize = new Size(474, 348);
    DoubleBuffered = true;
    FormBorderStyle = FormBorderStyle.None;
    using (var path = new System.Drawing.Drawing2D.GraphicsPath()) {
      path.AddArc(0, 0, 26, 26, 180, 90);
      path.AddArc(448, 0, 26, 26, 270, 90);
      path.AddArc(448, 322, 26, 26, 0, 90);
      path.AddArc(0, 322, 26, 26, 90, 90);
      path.CloseFigure();
      Region = new Region(path);
    }
    var mini =
        Btn("−", 396, 6, 30, () => WindowState = FormWindowState.Minimized);
    var close = Btn("×", 430, 6, 30, Close);
    Shown+=(s,e)=>{if(embedded)mini.Visible=close.Visible=false;};
    mini.BackColor = close.BackColor = BackColor;
    mini.ForeColor = close.ForeColor = Color.LightBlue;
    mini.Font = close.Font = new Font("Segoe UI", 13);
    close.FlatAppearance.MouseOverBackColor = Color.FromArgb(137, 51, 66);
    MaximizeBox = false;
    var area = Screen.AllScreens.FirstOrDefault(q => !q.Primary) ??
               Screen.PrimaryScreen;
    StartPosition = FormStartPosition.Manual;
    Location = new Point(area.WorkingArea.Left + 12, area.WorkingArea.Top + 24);
    list.Font = new Font("Segoe UI", 10);
    list.SetBounds(17, 68, 442, 209);
    list.BorderStyle = BorderStyle.None;
    list.BackColor = BackColor;
    list.ForeColor = ForeColor;
    list.MultiColumn = true;
    list.ColumnWidth = 145;
    list.CheckOnClick = true;
    list.Visible = false;
    Controls.Add(list);
#if PREVIEW
    pref=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings","animais.txt");
#endif
    var file=File.Exists(pref+".v1")?pref+".v1":pref;
    var saved=ids;
    try{if(File.Exists(file))saved=FilterConfig.Read(File.ReadAllLines(file),ids);}
    catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
    for (int i = 0; i < ids.Length; i++)
      list.Items.Add(names[i], saved.Contains(ids[i]));
    var all = Btn("Todos", 12, 307, 80, () => SelectAll(true));
    var none = Btn("Limpar", 98, 307, 80, () => SelectAll(false));
    all.Visible = none.Visible = false;
    var menu =
        new ContextMenuStrip { BackColor = BackColor, ForeColor = Color.White,
                               ShowImageMargin = false,
                               Renderer = new DarkMenu() };
    var picker = Btn("Usar filtros", 78, 306, 244,
                     () => menu.Show(this, new Point(78, 305),
                                     ToolStripDropDownDirection.AboveRight));
    picker.TextAlign = ContentAlignment.MiddleLeft;
    picker.Padding = new Padding(8, 0, 0, 0);
    picker.Paint += (s, e) =>
        e.Graphics.DrawString("▾", Font, Brushes.Aquamarine, 218, 6);
    picker.ForeColor = mint;
    picker.Disposed += (s, e) => menu.Dispose();
    Button filter = null;
    filter = Btn("Espécies", 334, 306, 124, () => {
      if (list.Visible) {
        try {
          Directory.CreateDirectory(Path.GetDirectoryName(pref));
          Places.Write(pref+".v1",FilterConfig.Write(list.CheckedIndices.Cast<int>().Select(i => ids[i])));
        } catch (UnauthorizedAccessException) {
          MessageBox.Show("Sem acesso para salvar a seleção.");return;
        } catch (IOException) {
          MessageBox.Show("Erro salvando seleção.");
          return;
        }
      }
      all.Visible = none.Visible = list.Visible = !list.Visible;
      picker.Visible = !list.Visible;
      if (!list.Visible)
        search.SelectedIndex = 0;
      filter.Text = list.Visible ? "Aplicar" : "Espécies";
      Invalidate();
    });
    search.SetBounds(78, 309, 244, 25);
    search.FlatStyle = FlatStyle.Flat;
    search.BackColor = Color.FromArgb(25, 49, 59);
    search.ForeColor = Color.White;
    search.Font = new Font("Segoe UI", 10);
    search.DropDownStyle = ComboBoxStyle.DropDownList;
    search.Items.Add("Usar filtros");
    foreach (string name in names)
      search.Items.Add("Buscar " + name);
    search.SelectedIndex = 0;
    search.SelectedIndexChanged += (s, e) => {
      picker.Text = search.Text;
      Invalidate();
    };
    search.Visible = false;
    for (int i = 0; i < search.Items.Count; i++) {
      int choice = i;
      menu.Items.Add(search.Items[i].ToString(), null,
                     (s, e) => search.SelectedIndex = choice);
    }
    Controls.Add(search);
    var timer = new Timer { Interval = 160 };
    timer.Tick += (s, e) => {
      if (!Session.Replay&&health.Expire()){gate.Lost(sinceStart.ElapsedMilliseconds);frame="";Invalidate();}
      if(gate.Expired(sinceStart.ElapsedMilliseconds))Forget();
      if ((DateTime.UtcNow - last).TotalSeconds > 2)
        Invalidate();
    };
    Shown += (s, e) => {
      timer.Start();
      if(Session.Replay)Session.Play(this,Receive);else StartReader();
    };
    FormClosed += (s, e) => {
      timer.Stop();
      if(engine!=null)engine.Dispose();
      if (reader != null && !reader.HasExited)
        reader.Kill();
    };
  }
  void SelectAll(bool value) {
    for (int i = 0; i < ids.Length; i++)
      list.SetItemChecked(i, value);
  }
  partial void ForgetAnimal();
  readonly LossGate gate=new LossGate();
  readonly Stopwatch sinceStart=Stopwatch.StartNew();
  void Forget(){gate.Clear();ForgetAnimal();memory.Clear();sightings.Clear();frame="";}
  void Receive(string line){
    if(line==null)health.Set(Health.Lost,"Leitor encerrado");
    else if(!health.Accept(line,false,engine==null?0:engine.QueueMs)){frame="";line="";}
    if(gate.Expired(sinceStart.ElapsedMilliseconds))Forget();
    if(String.IsNullOrEmpty(line)){ForgetAnimal();gate.Lost(sinceStart.ElapsedMilliseconds);}
    else gate.Clear();
    if(line!=null&&Session.Recording)Session.Record(line);
          if (line == null) {
            frame = "";
            status = "Leitor encerrado. Reabra o Fauna.";
          } else if (line.Length > 0) {
            last = DateTime.UtcNow.AddMilliseconds(engine==null?0:-engine.QueueMs);
            frame = line;
            Remember(frame);
          } else {frame="";status = "Buscando posição…";}
          Invalidate();
  }
  void StartReader() {
    var game = Process.GetProcessesByName("Minecraft.Windows").FirstOrDefault();
    if (game == null) {health.Set(Health.Lost,"Minecraft fechado");
      status = "Abra o Minecraft e reinicie o Fauna.";
      Invalidate();
      return;
    }
    if(!health.Check(game)){Invalidate();return;}
    if(EngineClient.Enabled){engine=new EngineClient(game,this,"fauna",Receive,Forget);return;}
    reader =
        new Process { StartInfo = new ProcessStartInfo(
                          Path.Combine(Application.StartupPath, "animals.exe"),
                          game.Id.ToString()) { UseShellExecute = false,
                                                RedirectStandardOutput = true,
                                                CreateNoWindow = true } };
    reader.OutputDataReceived += (s, e) => {
      try {
        BeginInvoke((Action)(() => {
          Receive(e.Data);
        }));
      } catch (InvalidOperationException) {
      }
    };
    try{reader.Start();reader.BeginOutputReadLine();}catch(System.ComponentModel.Win32Exception){reader=null;health.Set(Health.Lost,"Leitor indisponível");Invalidate();}
  }
  static double N(string s) {
    return double.Parse(s, CultureInfo.InvariantCulture);
  }
  Color soft = Color.FromArgb(150, 183, 198),
        gold = Color.FromArgb(255, 199, 91);
  Color[] palette = {
    Color.FromArgb(255, 207, 150), Color.FromArgb(181, 201, 255),
    Color.FromArgb(255, 151, 169), Color.FromArgb(255, 218, 85),
    Color.FromArgb(142, 215, 255), Color.FromArgb(192, 180, 255),
    Color.FromArgb(112, 232, 197)
  };
  void LabelAt(Graphics g, string s, int x, int y, Color c, int size = 12,
               bool bold = false) {
    using (var font = new Font(
               "Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular,
               GraphicsUnit.Pixel)) using (var brush = new SolidBrush(c))
        g.DrawString(s, font, brush, x, y);
  }
  Point grab;
  bool moving;
  protected override void OnMouseDown(MouseEventArgs e) {
    base.OnMouseDown(e);
    if (!embedded && e.Button == MouseButtons.Left) {
      moving = true;
      grab = e.Location;
      Capture = true;
    }
  }
  protected override void OnMouseMove(MouseEventArgs e) {
    base.OnMouseMove(e);
    if (moving && Capture && e.Button == MouseButtons.Left)
      Location = new Point(Left + e.X - grab.X, Top + e.Y - grab.Y);
  }
  protected override void OnMouseUp(MouseEventArgs e) {
    moving = false;
    Capture = false;
    base.OnMouseUp(e);
  }
  protected override void OnPaint(PaintEventArgs e) {
    base.OnPaint(e);
    var g = e.Graphics;
    g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
    g.TextRenderingHint =
        System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
    using (var ring = new Pen(Color.FromArgb(43, 76, 87))) using (
        var accent = new SolidBrush(mint)) {
      g.FillEllipse(accent, 21, 21, 13, 9);
      foreach (var p in new[] { new Point(17, 16), new Point(22, 11),
                                new Point(28, 11), new Point(33, 16) })
        g.FillEllipse(accent, p.X, p.Y, 5, 6);
      LabelAt(g, Session.Replay?"REPLAY":Session.Recording?"● REC":embedded?"F A U N A":"G E O S C A N", 44, 11, mint, 14, true);
      LabelAt(g,Session.Replay?"FAUNA":health.State==Health.Live?"Ao vivo":"FAUNA",147,13,soft,12,true);
      g.DrawLine(ring, 16, 41, 458, 41);
      g.DrawLine(ring, 16, 294, 458, 294);
      if (list.Visible)
        return;
      if (frame == "" || (!Session.Replay && (DateTime.UtcNow - last).TotalMilliseconds >= Health.TimeoutMs)) {
        LabelAt(g,health.State,22,110,Color.Orange,16,true);
        LabelAt(g,health.State==Health.Waiting?status:health.Detail,22,147,soft,13);
        return;
      }
      var parts = frame.Split('|');
      var v = parts[0].Split(',');
      double x = N(v[0]), y = N(v[1]), z = N(v[2]), yaw = N(v[3]);
      double r = (yaw == 999 ? 180 : yaw) * Math.PI / 180;
      LabelAt(g, "Y " + Math.Floor(y), 223, 12, mint, 13, true);
      LabelAt(g,
              yaw == 999 ? "NORTE"
                         : "AZ  " + ((yaw + 360) % 360).ToString("0.0") + "°",
              297, 13, soft, 12, true);
      for (int k = 30; k <= 90; k += 30)
        g.DrawEllipse(ring, 104 - k, 148 - k, k * 2, k * 2);
      g.DrawLine(ring, 14, 148, 194, 148);
      g.DrawLine(ring, 104, 58, 104, 238);
      for (int j = 0; j < 36; j++) {
        double a = j * Math.PI / 18;
        float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
        g.DrawLine(ring, 104 + 90 * c, 148 + 90 * s, 104 + 94 * c,
                   148 + 94 * s);
      }
      int focus = search.SelectedIndex - 1;
      var rows = new List<Tuple<double, int, Spot>>();
      foreach (string part in parts.Skip(1)) {
        var a = part.Split(',');
        int id = Array.IndexOf(ids, a[0]);
        if (id < 0 || (focus >= 0 ? id != focus : !list.GetItemChecked(id)))
          continue;
        var pt = new Spot { Kind = id, X = N(a[1]), Y = N(a[2]), Z = N(a[3]),
                            Seen = last };
        rows.Add(Tuple.Create(pt.Distance(x, y, z), id, pt));
        var q = Relative(pt.X - x, pt.Z - z, r);
        using (var brush = new SolidBrush(palette[id % palette.Length]))
            g.FillEllipse(brush, q.X - 3.5f, q.Y - 16.5f, 7, 7);
      }
      g.FillPolygon(accent,
                    new Point[] { new Point(104, 139), new Point(111, 155),
                                  new Point(104, 152), new Point(97, 155) });
      LabelAt(g, "RAIO   /   96 m", 64, 249, soft, 11, true);
      rows.Sort((a, b) => a.Item1.CompareTo(b.Item1));
      Spot target = null;
      if (rows.Count > 0)
        target = rows[0].Item3;
      else if (focus >= 0)
        memory.TryGetValue(focus, out target);
      bool live = rows.Count > 0;
      var ink = live ? mint : gold;
      if (focus < 0) {
        LabelAt(g, "ESPÉCIE", 211, 54, soft, 10, true);
        LabelAt(g, "DIST.", 335, 54, soft, 10, true);
        LabelAt(g, "CAMADA", 405, 54, soft, 10, true);
        int row = 0;
        foreach (var group in rows.GroupBy(t => t.Item2).Take(9)) {
          int top = 74 + row * 20;
          if (row++ == 0)
            using (var br = new SolidBrush(Color.FromArgb(30, 51, 61)))
                g.FillRectangle(br, 208, top - 1, 250, 20);
          using (var br = new SolidBrush(palette[group.Key % palette.Length]))
              g.FillEllipse(br, 214, top + 6, 7, 7);
          LabelAt(g, names[group.Key] + " ×" + group.Count(), 224, top,
                  Color.White, 12, row == 1);
          LabelAt(g, group.First().Item1.ToString("0.0") + " m", 335, top,
                  Color.White);
          LabelAt(g, "Y " + Math.Floor(group.First().Item3.Y), 405, top, mint,
                  12, true);
        }
      }
      if (target == null) {
        LabelAt(g,
                focus >= 0 ? "Procurando " + names[focus] + "…"
                : list.CheckedItems.Count == 0 ? "Selecione as espécies"
                                               : "Sem animais à vista",
                211, 108, soft, 14, true);
        LabelAt(g,
                "XYZ   " + Math.Floor(x) + "   " + Math.Floor(y) + "   " +
                    Math.Floor(z),
                14, 270, soft);
      } else {
        double dx = target.X - x, dz = target.Z - z;
        var q = Relative(dx, dz, r);
        double a = Math.Atan2(q.X - 104, 161 - q.Y);
        bool here = dx * dx + dz * dz < .65 * .65;
        if (!live)
          g.DrawEllipse(Pens.Gold, q.X - 4, q.Y - 17, 8, 8);
        if (!here) {
          Func<double, double, PointF> arrow = (d, o) =>
              new PointF((float)(104 + d * Math.Sin(a + o)),
                         (float)(148 - d * Math.Cos(a + o)));
          using (var br = new SolidBrush(ink))
              g.FillPolygon(br, new[] { arrow(94, 0), arrow(79, -.09),
                                        arrow(83, 0), arrow(79, .09) });
        }
        string coords =
            string.Format("X {0}    Y {1}    Z {2}", Math.Floor(target.X),
                          Math.Floor(target.Y), Math.Floor(target.Z));
        var turn = here ? "Mesma coluna"
                   : Math.Abs(a) < .05
                       ? "Siga em frente"
                       : "Vire " + Math.Round(Math.Abs(a) * 180 / Math.PI) +
                             "° " + (a < 0 ? "à esquerda" : "à direita");
        if (focus >= 0) {
          var age = DateTime.UtcNow - target.Seen;
          var label = live ? "AO VIVO   ·   " + rows.Count + " À VISTA"
                           : "ÚLTIMA POSIÇÃO   ·   " +
                                 (age.TotalMinutes >= 1
                                      ? (int)age.TotalMinutes + " MIN"
                                      : (int)age.TotalSeconds + " S");
          using (var br = new SolidBrush(ink)) g.FillEllipse(br, 215, 65, 7, 7);
          LabelAt(g, label, 226, 60, ink, 11, true);
          LabelAt(g, names[focus], 211, 83, Color.White, 21, true);
          LabelAt(g, target.Distance(x, y, z).ToString("0.0") + " m", 209, 110,
                  ink, 30, true);
          LabelAt(g, turn, 212, 155, Color.White, 15, true);
          g.DrawLine(ring, 214, 190, 457, 190);
          LabelAt(g, coords, 212, 203, Color.White, 13, true);
          double dy = Math.Floor(target.Y) - Math.Floor(y);
          LabelAt(g,
                  dy == 0 ? "Mesma camada"
                          : (dy > 0 ? "↑  Suba " : "↓  Desça ") + Math.Abs(dy) +
                                " m",
                  212, 228, soft, 13);
          LabelAt(g,
                  live ? "XYZ   " + Math.Floor(x) + "   " + Math.Floor(y) +
                             "   " + Math.Floor(z)
                       : "O animal pode ter se movido.",
                  14, 270, live ? soft : gold);
        } else
          LabelAt(g, coords + "     ·     " + turn, 14, 270, Color.White, 12,
                  true);
      }
      LabelAt(g, "FILTRO", 18, 313, soft, 11, true);
    }
  }

  [STAThread]
  static void Main(string[] args) {
    if(!Session.Init(args,"fauna"))return;
    Application.EnableVisualStyles();
    Application.Run(new Fauna());
  }
}




