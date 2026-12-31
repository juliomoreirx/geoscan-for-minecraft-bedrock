using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

static class DialogTests {
 static readonly BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
 const string LiveFrame = "player,10,64,20|angles,0,0|sections,30,decoded,10,confirmed,5|loot_ready|minecraft:diamond_ore,12,64,20,2.0,dy,0";

 static List<string[]> ParseRows(string frame) {
  return frame.Split('|').Select(r => r.Split(',')).ToList();
 }

 static void Assert(bool condition, string message) {
  if (!condition) throw new Exception("DialogTests FAIL: " + message);
 }

 static void Pump(int ms = 80) {
  var sw = Stopwatch.StartNew();
  while (sw.ElapsedMilliseconds < ms) {
   var frame = new DispatcherFrame();
   Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => frame.Continue = false));
   Dispatcher.PushFrame(frame);
   Thread.Sleep(5);
  }
 }

 static bool WaitUntil(Func<bool> predicate, int timeoutMs = 4000) {
  var sw = Stopwatch.StartNew();
  while (!predicate() && sw.ElapsedMilliseconds < timeoutMs) Pump(15);
  return predicate();
 }

 static IEnumerable<T> FindAll<T>(DependencyObject root) where T : DependencyObject {
  if (root == null) yield break;
  var seen = new HashSet<DependencyObject>();
  var queue = new Queue<DependencyObject>();
  queue.Enqueue(root);
  seen.Add(root);
  while (queue.Count > 0) {
   var cur = queue.Dequeue();
   var match = cur as T;
   if (match != null) yield return match;
   if (cur is Visual || cur is System.Windows.Media.Media3D.Visual3D) {
    int count = VisualTreeHelper.GetChildrenCount(cur);
    for (int i = 0; i < count; i++) {
     var child = VisualTreeHelper.GetChild(cur, i);
     if (child != null && seen.Add(child)) queue.Enqueue(child);
    }
   }
   foreach (var obj in LogicalTreeHelper.GetChildren(cur)) {
    var dep = obj as DependencyObject;
    if (dep != null && seen.Add(dep)) queue.Enqueue(dep);
   }
  }
 }

 static Button FindButton(Window w, string text) {
  return FindAll<Button>(w).FirstOrDefault(b => string.Equals(b.Content as string, text, StringComparison.Ordinal));
 }

 static void ClickButton(Button b) {
  Assert(b != null, "Expected button not found");
  Assert(b.IsEnabled, "Button is disabled: " + b.Content);
  b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b));
 }

 static void SendEscape(Window w) {
  var source = PresentationSource.FromVisual(w);
  Assert(source != null, "Window PresentationSource missing");
  var args = new KeyEventArgs(Keyboard.PrimaryDevice, source, 0, Key.Escape) {
   RoutedEvent = UIElement.PreviewKeyDownEvent
  };
  w.RaiseEvent(args);
 }

 static object GetMember(object target, string name) {
  var f = target.GetType().GetField(name, Flags);
  if (f != null) return f.GetValue(target);
  return target.GetType().GetProperty(name, Flags).GetValue(target, null);
 }

 static void InvokeMethod(object target, string name, params object[] args) {
  target.GetType().GetMethod(name, Flags).Invoke(target, args);
 }

 static void TestConfirmDefaultAndButtons() {
  bool checkedDefault = false;
  WpfDialogs.OnDialogOpened = w => {
   var no = FindButton(w, "Não");
   var yes = FindButton(w, "Sim");
   Assert(no != null && yes != null, "Confirm buttons missing");
   Assert(no.IsDefault && no.IsCancel, "Não must be default and cancel");
   Assert(!yes.IsDefault && !yes.IsCancel, "Sim must not be default or cancel");
   Assert(ReferenceEquals(Keyboard.FocusedElement, no), "Initial focus must be on Não");
   checkedDefault = true;
   SendEscape(w);
  };
  Assert(!WpfDialogs.Confirm("Teste cancelar?", "GeoScan"), "Esc must cancel Confirm");
  Assert(checkedDefault, "Confirm dialog did not open");

  WpfDialogs.OnDialogOpened = w => {
   var no = FindButton(w, "Não");
   Assert(ReferenceEquals(Keyboard.FocusedElement, no), "Default focus not on Não");
   ClickButton(no);
  };
  Assert(!WpfDialogs.Confirm("Teste Não?", "GeoScan"), "Clicking Não must return false");

  WpfDialogs.OnDialogOpened = w => ClickButton(FindButton(w, "Sim"));
  Assert(WpfDialogs.Confirm("Teste Sim?", "GeoScan"), "Clicking Sim must return true");
  WpfDialogs.OnDialogOpened = null;
  Console.WriteLine("PASS WPF Confirm default Não, focus, Esc cancel and Sim accept");
 }

 static void TestUnifiedExitNoticesAndModalFlow() {
  var prefsDir = Path.Combine(Session.DataRoot, "GeoScan");
  Directory.CreateDirectory(prefsDir);

  var u = (Unified)Activator.CreateInstance(typeof(Unified), Flags, null, new object[] { Process.GetCurrentProcess() }, null);
  var radar = (Radar)GetMember(u, "radar");
  var fauna = (Fauna)GetMember(u, "fauna");
  try {
   u.Show();
   Assert(WaitUntil(() => u.IsLoaded), "Unified window did not load");
   Pump(60);
   Assert(!typeof(System.Windows.Forms.Form).IsAssignableFrom(typeof(Radar)) && !typeof(System.Windows.Forms.Form).IsAssignableFrom(typeof(Fauna)), "Radar and Fauna must not be WinForms Forms");
   Assert(GetMember(radar, "tray") == null, "Unified DialogTestMode must not create tray");
   Assert(GetMember(radar, "engine") == null, "Unified DialogTestMode must not start Radar reader");
   Assert(GetMember(fauna, "engine") == null, "Unified DialogTestMode must not start Fauna reader");
   Assert(!((DispatcherTimer)GetMember(u, "timer")).IsEnabled, "Unified DialogTestMode must not start Unified timer");
   Assert(!((DispatcherTimer)GetMember(radar, "timer")).IsEnabled, "Unified DialogTestMode must not start Radar timer");
   Assert(!((DispatcherTimer)GetMember(fauna, "timer")).IsEnabled, "Unified DialogTestMode must not start Fauna timer");
   Assert(GetMember(u, "speaker") == null, "Unified DialogTestMode must not start voice");
   Assert(((Health)GetMember(radar, "health")).State == Health.Waiting, "Unified DialogTestMode must not query Minecraft package");

   // Invisible owned window must be ignored by DeepestOwned
   var hiddenOwned = new Window { Owner = u, Width = 80, Height = 60, ShowInTaskbar = false, ShowActivated = false };
   hiddenOwned.Show();
   hiddenOwned.Hide();
   Assert(WpfDialogs.DeepestOwned(u) == null, "DeepestOwned must ignore invisible owned windows");
   hiddenOwned.Close();

   // 1) Base persistence failure rollback + WPF notice owned by Unified
   radar.Sample(ParseRows(LiveFrame));
   var world = new Places(prefsDir, "BaseRollback", 0);
   world.Create();
   radar.Bind("BaseRollback", radar.Generation, false);
   File.WriteAllText(world.Home, "");
   Window baseNoticeOwner = null;
   string baseNoticeTitle = null;
   WpfDialogs.OnDialogOpened = w => {
    baseNoticeOwner = w.Owner;
    baseNoticeTitle = w.Title;
    ClickButton(FindButton(w, "OK"));
   };
   using (new FileStream(world.Home, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
    radar.Command("base");
   }
   Assert(baseNoticeTitle == "Falha ao salvar base", "Expected base failure notice, got " + baseNoticeTitle);
   Assert(ReferenceEquals(baseNoticeOwner, u), "Base failure notice must be owned by Unified");
   Assert(!radar.HasBase, "Base must roll back when SaveHome fails");

   // 1b) Unified Filters persistence failure preserves in-memory mask, notice owned by Filters;
   // UiFilters/UiCommands while child Notice is open over Filters must activate the child Notice, not disabled Filters
   var orePrefs = Path.Combine(prefsDir, "minerios.txt.v1");
   if (!File.Exists(orePrefs)) File.WriteAllText(orePrefs, "");
   Window unifiedFilterWin = null;
   Window unifiedOreNoticeWin = null;
   Window unifiedOreNoticeOwner = null;
   string unifiedOreNoticeText = null;
   int unifiedFilterOpens = 0;
   int commandsOpensDuringFilter = 0;
   WpfDialogs.OnDialogOpened = w => {
    if (w.Title.Contains("Filtrar minérios")) {
     unifiedFilterOpens++;
     unifiedFilterWin = w;
     // Repeated UiFilters while already open activates existing Filters and does not stack
     WpfDialogs.LastActivated = null;
     radar.UiFilters();
     Pump(25);
     Assert(unifiedFilterOpens == 1, "Repeated UiFilters must not stack Filters modal");
     Assert(ReferenceEquals(WpfDialogs.LastActivated, unifiedFilterWin), "UiFilters must activate open Filters singleton");
     ClickButton(FindButton(w, "Limpar"));
     var boxes = FindAll<CheckBox>(w).ToList();
     boxes[0].IsChecked = true; // Diamond => mask 1
     ClickButton(FindButton(w, "Aplicar"));
    } else if (w.Title.Contains("Comandos")) {
     commandsOpensDuringFilter++;
     w.Close();
    } else if (w.Title == "GeoScan") {
     unifiedOreNoticeWin = w;
     unifiedOreNoticeOwner = w.Owner;
     unifiedOreNoticeText = string.Join(" ", FindAll<TextBlock>(w).Select(t => t.Text));
     // While child Notice is on top of Filters, tray/shortcut hooks must prioritize deepest visible child modal
     WpfDialogs.LastActivated = null;
     radar.UiFilters();
     Pump(25);
     Assert(ReferenceEquals(WpfDialogs.LastActivated, w), "UiFilters over child modal must activate child modal, not disabled Filters");
     WpfDialogs.LastActivated = null;
     radar.UiCommands();
     Pump(25);
     Assert(ReferenceEquals(WpfDialogs.LastActivated, w), "UiCommands over child modal must activate child modal, not open Commands");
     Assert(commandsOpensDuringFilter == 0, "UiCommands must not open Commands while child modal is active");
     ClickButton(FindButton(w, "OK"));
    }
   };
   radar.Privacy(false);
   using (new FileStream(orePrefs, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
    InvokeMethod(u, "Filters", false);
   }
   Assert(radar.selected == 1, "Unified in-memory ore mask must stay applied after persistence failure");
   Assert(unifiedOreNoticeText != null && unifiedOreNoticeText.Contains("Filtro aplicado só nesta sessão."), "Expected Unified ore persistence failure notice");
   Assert(ReferenceEquals(unifiedOreNoticeOwner, unifiedFilterWin), "Unified ore persistence notice must be owned by Filters dialog");
   Assert(unifiedOreNoticeWin != null, "Unified ore persistence notice did not open");

   // 1c) Commands with child modal on top: UiCommands and UiFilters hooks must activate child modal, not disabled Commands
   Window commandsWin = null;
   Window childOverCommands = null;
   int commandsOpens = 0;
   int filtersOpensOverCommands = 0;
   WpfDialogs.OnDialogOpened = w => {
    if (w.Title.Contains("Comandos e ajustes")) {
     commandsOpens++;
     commandsWin = w;
     WpfDialogs.Notice("Modal filho sobre comandos", "Filho", wpfOwner: w);
     SendEscape(w);
    } else if (w.Title == "Filho") {
     childOverCommands = w;
     WpfDialogs.LastActivated = null;
     radar.UiCommands();
     Pump(25);
     Assert(ReferenceEquals(WpfDialogs.LastActivated, w), "UiCommands with child modal must activate child modal, not disabled Commands");
     WpfDialogs.LastActivated = null;
     radar.UiFilters();
     Pump(25);
     Assert(ReferenceEquals(WpfDialogs.LastActivated, w), "UiFilters with child modal over Commands must activate child modal");
     Assert(commandsOpens == 1 && filtersOpensOverCommands == 0, "Hooks must not stack Commands or Filters while child modal is open");
     ClickButton(FindButton(w, "OK"));
    } else if (w.Title.Contains("Filtrar minérios")) {
     filtersOpensOverCommands++;
     w.Close();
    }
   };
   InvokeMethod(u, "Commands", "");
   Assert(commandsWin != null && childOverCommands != null, "Commands + child modal flow did not run");

   // 2) Global AskExit via radar.UiExit: default Não + repeated calls while open do not stack
   int confirmCalls = 0;
   Window confirmOwner = null;
   WpfDialogs.OnDialogOpened = w => {
    confirmCalls++;
    confirmOwner = w.Owner;
    // Trigger repeated exit requests while confirmation is already active
    InvokeMethod(radar, "AskExit");
    u.RequestExit();
    Pump(20);
    Assert(confirmCalls == 1, "Repeated exit calls must not stack confirmations");
    SendEscape(w);
   };
   InvokeMethod(radar, "AskExit");
   Assert(WaitUntil(() => confirmCalls == 1), "AskExit did not open exit confirmation");
   Pump(40);
   Assert(u.IsLoaded && u.IsVisible, "Canceled AskExit must keep Unified open");
   Assert(ReferenceEquals(confirmOwner, u), "Exit confirmation must be owned by Unified");

   // 3) Global AskExit while a modal dialog (Filters) is open: Cancel keeps both open, Accept closes both with ONE confirmation
   Window openedFilter = null;
   Window modalConfirmOwner = null;
   int modalExitPrompts = 0;
   int phase = 0;
   WpfDialogs.OnDialogOpened = w => {
    if (w.Title.Contains("Filtrar minérios")) {
     openedFilter = w;
     // Phase 1: Request exit while modal is open and cancel it
     phase = 1;
     u.RequestExit();
    } else if (w.Title == "GeoScan") {
     modalExitPrompts++;
     modalConfirmOwner = w.Owner;
     if (phase == 1) {
      // Cancel first exit prompt -> modal must stay open, then trigger second exit prompt and accept
      ClickButton(FindButton(w, "Não"));
      phase = 2;
      u.Dispatcher.BeginInvoke(new Action(() => {
       Assert(openedFilter != null && openedFilter.IsVisible, "Canceling exit over modal must keep modal open");
       u.RequestExit();
      }), DispatcherPriority.Background);
     } else if (phase == 2) {
      ClickButton(FindButton(w, "Sim"));
     }
    }
   };
   radar.Privacy(false);
   InvokeMethod(u, "Filters", false);
   Assert(WaitUntil(() => !u.IsLoaded), "Accepting exit over modal must close Unified");
   Assert(openedFilter != null && !openedFilter.IsVisible, "Accepting exit over modal must close modal dialog");
   Assert(ReferenceEquals(modalConfirmOwner, openedFilter), "Exit confirmation over modal must be owned by active modal");
   Assert(modalExitPrompts == 2, "Expected exactly 2 exit prompts (1 cancel + 1 accept, never double on close), got " + modalExitPrompts);
  } finally {
   if (u.IsLoaded) {
    typeof(Unified).GetField("ending", Flags).SetValue(u, true);
    WpfDialogs.CloseOwned(u);
    u.Close();
   }
  }

  // 4) Direct Close() goes through same single confirmation flow (Cancel then Accept)
  var u2 = (Unified)Activator.CreateInstance(typeof(Unified), Flags, null, new object[] { Process.GetCurrentProcess() }, null);
  try {
   u2.Show();
   Assert(WaitUntil(() => u2.IsLoaded), "Second Unified did not load");
   Pump(40);
   int closePrompts = 0;
   WpfDialogs.OnDialogOpened = w => {
    closePrompts++;
    ClickButton(FindButton(w, closePrompts == 1 ? "Não" : "Sim"));
   };
   u2.Close();
   Pump(30);
   Assert(u2.IsLoaded && u2.IsVisible, "Canceling direct Close must keep Unified open");
   u2.Close();
   Assert(WaitUntil(() => !u2.IsLoaded), "Accepting direct Close must close Unified");
   Assert(closePrompts == 2, "Direct Close must prompt once per attempt, got " + closePrompts);
  } finally {
   if (u2.IsLoaded) {
    typeof(Unified).GetField("ending", Flags).SetValue(u2, true);
    WpfDialogs.CloseOwned(u2);
    u2.Close();
   }
  }

  Assert(!File.Exists(Path.Combine(prefsDir, "janela", "ultimo.txt")), "DialogTestMode must not persist Unified layout");
  WpfDialogs.OnDialogOpened = null;
  Console.WriteLine("PASS Unified base rollback, modal priority hooks, single exit confirmation, repeated AskExit guard and modal-over-modal exit");
 }

 static void TestSessionErrorNotice() {
  string title = null, body = null;
  WpfDialogs.OnDialogOpened = w => {
   title = w.Title;
   body = string.Join(" ", FindAll<TextBlock>(w).Select(t => t.Text));
   ClickButton(FindButton(w, "OK"));
  };
  bool ok = Session.Init(new[] { "--replay", "invalido.txt" }, "radar");
  WpfDialogs.OnDialogOpened = null;
  Assert(!ok, "Invalid replay extension must fail Session.Init");
  Assert(title == "GeoScan · Sessão" && body != null && body.Contains(".gsrec"), "Expected WPF Session error notice");
  Console.WriteLine("PASS Session.Init WPF error notice");
 }

 static void TestUnifiedHostLifecycle() {
  var prefsDir = Path.Combine(Session.DataRoot, "GeoScan");
  Directory.CreateDirectory(prefsDir);
  var legacy = Path.Combine(prefsDir, "ultima-morte.csv");

  using (var radar = Radar.Embed(Process.GetCurrentProcess())) {
   radar.Sample(ParseRows(LiveFrame));
   File.WriteAllText(legacy, "death,10,20,30,3");
   bool rejected = false;
   try { radar.Bind("DimInvalida", radar.Generation, true); }
   catch (InvalidDataException) { rejected = true; }
   Assert(rejected, "Radar.Bind must reject legacy death dimension outside 0..2");

   const string validLegacy = "death,14,64,-8,0";
   File.WriteAllText(legacy, validLegacy);
   radar.Bind("HostImport", radar.Generation, true);
   Assert(File.ReadAllText(legacy) == validLegacy, "Radar.Bind import must preserve ultima-morte.csv");
   var importedDeath = new Places(prefsDir, "HostImport", 0).Death;
   Assert(File.Exists(importedDeath) && File.ReadAllText(importedDeath).Trim() == validLegacy, "Radar.Bind import missing target death file");
   Assert(radar.Profile == "Temporário", "Radar.Bind import must not auto-activate profile");

   var hud = new MicroHud();
   using (var f = new Fauna()) {
    f.TemporarySpecies(Enumerable.Repeat(true, f.Species.Length).ToArray());
    f.FocusIndex = 0;
    InvokeMethod(f, "Receive", "0,20,0,0|cow,6,20,0,1");
    f.ShowAnimal(hud);
    Assert(f.View().Aim != null && f.View().Aim.Key == "cow/1", "Fauna embedded Receive/View mismatch");
    f.Close();
   }
   hud.Close();
   radar.Close();
  }

  var u = (Unified)Activator.CreateInstance(typeof(Unified), Flags, null, new object[] { Process.GetCurrentProcess() }, null);
  var embeddedRadar = (Radar)GetMember(u, "radar");
  try {
   u.Show();
   Assert(WaitUntil(() => u.IsLoaded), "Unified host lifecycle window did not load");
   Pump(30);
   embeddedRadar.Close();
   Assert(WaitUntil(() => !u.IsLoaded), "Closing embedded Radar must close Unified without second prompt");
  } finally {
   if (u.IsLoaded) {
    typeof(Unified).GetField("ending", Flags).SetValue(u, true);
    WpfDialogs.CloseOwned(u);
    u.Close();
   }
  }
  Console.WriteLine("PASS Unified host lifecycle, Radar.Bind import, Fauna ShowAnimal and Radar close propagation");
 }

 internal static void Run() {
  Assert(Session.Portable, "DialogTests must run in isolated portable mode");
  WpfDialogs.DialogTestMode = true;
  try {
   TestConfirmDefaultAndButtons();
   TestUnifiedExitNoticesAndModalFlow();
   TestUnifiedHostLifecycle();
   TestSessionErrorNotice();
   Console.WriteLine("PASS all WPF dialog STA regression tests");
  } finally {
   WpfDialogs.DialogTestMode = false;
   WpfDialogs.OnDialogOpened = null;
   WpfDialogs.LastActivated = null;
  }
 }
}
