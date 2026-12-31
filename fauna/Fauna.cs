using GeoScan.Core;
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Threading;

partial class Fauna : IDisposable {
  readonly Health health=new Health();
  readonly FaunaState state = new FaunaState();
  readonly Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
  readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
  readonly Stopwatch sinceStart = Stopwatch.StartNew();
  static readonly string[] names =
      ("Vaca|Ovelha|Porco|Galinha|Cavalo|Lobo|Gato|Abelha|Tartaruga|Panda|" +
       "Coelho|Cabra|Burro|Raposa|Lhama|Papagaio|Axolote|Tatu|Camelo|Sapo|" +
       "Jaguatirica|Coguvaca|Mula|Urso polar|Farejador")
          .Split('|');
  static readonly string[] paletteHex = {
    "FFCF96", "B5C9FF", "FF97A9", "FFDA55", "8ED7FF", "C0B4FF", "70E8C5"
  };
  string pref = Path.Combine(
      Session.DataRoot,
      Session.Replay?"GeoScanReplay":"GeoScanFauna", "animais.txt");
  EngineClient engine;
  IDisposable replay;
  bool disposed;
  string frame { get { return state.Frame; } }
  DateTime last { get { return state.Last; } }

  public Fauna() {
#if PREVIEW
    pref=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"settings","animais.txt");
#endif
    var file=File.Exists(pref+".v1")?pref+".v1":pref;
    try{if(File.Exists(file))state.Load(File.ReadAllLines(file));}
    catch(InvalidDataException){}catch(IOException){}catch(UnauthorizedAccessException){}
    timer.Tick += (s, e) => {
      if (!Session.Replay&&health.Expire())state.Timeout(sinceStart.ElapsedMilliseconds);
      state.CheckGap(sinceStart.ElapsedMilliseconds);
    };
  }

  internal void StartPanel() {
    if (disposed) return;
    timer.Start();
    if (Session.Replay) replay = Session.Play(Receive);
    else StartReader();
  }

  void Forget(){state.Forget();}

  void Receive(string line){
    if(line==null)health.Set(Health.Lost,"Leitor encerrado");
    else if(!health.Accept(line,false,engine==null?0:engine.QueueMs))line="";
    if(line!=null&&Session.Recording)Session.Record(line);
    state.Receive(line,sinceStart.ElapsedMilliseconds,
                  DateTime.UtcNow.AddMilliseconds(engine==null?0:-engine.QueueMs));
  }

  void StartReader() {
    var game = Process.GetProcessesByName("Minecraft.Windows").FirstOrDefault();
    if (game == null) {
      health.Set(Health.Lost,"Minecraft fechado");
      return;
    }
    if(!health.Check(game))return;
    engine=new EngineClient(game,dispatcher,"fauna",Receive,Forget);
  }

  internal void Close() { Dispose(); }

  public void Dispose() {
    if (disposed) return;
    disposed = true;
    timer.Stop();
    if (replay != null) { replay.Dispose(); replay = null; }
    if (engine != null) { engine.Dispose(); engine = null; }
  }
}
