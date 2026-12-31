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
using Forms = System.Windows.Forms;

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
   Forms.Application.DoEvents();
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

 static Radar CreateStandaloneRadar() {
  return (Radar)Activator.CreateInstance(
   typeof(Radar), Flags, null,
   new object[] { Process.GetCurrentProcess(), 60, 60, 0, true, true }, null);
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

 static void TestStandaloneOreSelectorLifecycle() {
  var prefsDir = Path.Combine(Session.DataRoot, "GeoScan");
  Directory.CreateDirectory(prefsDir);
  var prefsFile = Path.Combine(prefsDir, "minerios.txt.v1");

  using (var radar = CreateStandaloneRadar()) {
   var handle = radar.Handle;
   radar.Show();
   Pump(40);

   // Discreet mode must block selector
   Assert(GetMember(radar, "tray") == null, "DialogTestMode must not create tray icon");
   Assert(GetMember(radar, "engine") == null && GetMember(radar, "reader") == null, "DialogTestMode must not start reader");
   Assert(!((Forms.Timer)GetMember(radar, "timer")).Enabled, "DialogTestMode must not start Radar timer");
   radar.Privacy(true);
   InvokeMethod(radar, "OpenSelector");
   Assert(GetMember(radar, "selector") == null, "Discreet must block OpenSelector");
   radar.Privacy(false);

   // Open modeless selector, verify Topmost, position on monitor, singleton, Esc cancel
   Window first = null;
   WpfDialogs.OnDialogOpened = w => { first = w; };
   InvokeMethod(radar, "OpenSelector");
   Assert(WaitUntil(() => first != null), "Modeless ore selector did not load");
   Assert(ReferenceEquals(GetMember(radar, "selector"), first), "selector field mismatch");
   Assert(first.Topmost, "Standalone ore selector must be Topmost");
   Assert(first.Title == "GeoScan | Minérios", "Unexpected selector title: " + first.Title);
   var area = Forms.Screen.FromControl(radar).WorkingArea;
   var src = PresentationSource.FromVisual(first);
   double dpiX = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
   double dpiY = src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
   Assert(first.Left * dpiX >= area.Left - 2 && first.Top * dpiY >= area.Top - 2, "Selector outside monitor WorkingArea");

   // Singleton check
   InvokeMethod(radar, "OpenSelector");
   Pump(30);
   Assert(ReferenceEquals(GetMember(radar, "selector"), first), "OpenSelector must be singleton");

   // Mask 0 must disable Aplicar and show warning
   int beforeMask = radar.selected;
   ClickButton(FindButton(first, "Limpar"));
   Pump(20);
   var applyBtn = FindButton(first, "Aplicar");
   Assert(!applyBtn.IsEnabled, "Aplicar must be disabled when 0 ores selected");
   Assert(FindAll<TextBlock>(first).Any(t => t.Text.Contains("Escolha pelo menos um minério")), "Missing zero-ore prompt");

   // Esc closes modeless selector and clears singleton field
   SendEscape(first);
   Assert(WaitUntil(() => GetMember(radar, "selector") == null), "Esc did not close modeless selector");
   Assert(radar.selected == beforeMask, "Esc must not mutate ore mask");

   // Re-open, select Diamond (0) + Iron (2) => mask 5, apply and persist
   Window second = null;
   WpfDialogs.OnDialogOpened = w => { second = w; };
   InvokeMethod(radar, "OpenSelector");
   Assert(WaitUntil(() => second != null), "Selector did not reopen");
   ClickButton(FindButton(second, "Limpar"));
   var boxes = FindAll<CheckBox>(second).ToList();
   Assert(boxes.Count == 10, "Expected 10 ore checkboxes, got " + boxes.Count);
   boxes[0].IsChecked = true;
   boxes[2].IsChecked = true;
   ClickButton(FindButton(second, "Aplicar"));
   Assert(WaitUntil(() => GetMember(radar, "selector") == null), "Aplicar did not close selector");
   Assert(radar.selected == 5, "Expected mask 5, got " + radar.selected);
   Assert(File.Exists(prefsFile), "minerios.txt.v1 was not persisted");

   // Persistence failure must preserve in-memory mask AND show WPF notice owned by active selector
   Window third = null;
   Window noticeOwner = null;
   string noticeText = null;
   WpfDialogs.OnDialogOpened = w => {
    if (w.Title == "GeoScan | Minérios") {
     third = w;
    } else if (w.Title == "GeoScan") {
     noticeOwner = w.Owner;
     noticeText = string.Join(" ", FindAll<TextBlock>(w).Select(t => t.Text));
     ClickButton(FindButton(w, "OK"));
    }
   };
   using (new FileStream(prefsFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
    InvokeMethod(radar, "OpenSelector");
    Assert(WaitUntil(() => third != null), "Selector did not open for failure test");
    ClickButton(FindButton(third, "Limpar"));
    var b3 = FindAll<CheckBox>(third).ToList();
    b3[1].IsChecked = true; // Emerald => mask 2
    ClickButton(FindButton(third, "Aplicar"));
    Assert(WaitUntil(() => GetMember(radar, "selector") == null), "Selector did not close after persistence failure");
   }
   Assert(radar.selected == 2, "In-memory mask must stay applied after persistence failure");
   Assert(noticeText != null && noticeText.Contains("Filtro aplicado só nesta sessão."), "Expected persistence failure notice");
   Assert(ReferenceEquals(noticeOwner, third), "Persistence failure notice must be owned by the active selector window");

   // Closing host Radar must close any open modeless selector
   Window fourth = null;
   WpfDialogs.OnDialogOpened = w => { fourth = w; };
   InvokeMethod(radar, "OpenSelector");
   Assert(WaitUntil(() => fourth != null && fourth.IsVisible), "Fourth selector did not open");
   radar.Close();
   Assert(WaitUntil(() => !fourth.IsVisible && GetMember(radar, "selector") == null), "Closing Radar must close modeless selector");
   Assert(!File.Exists(Path.Combine(prefsDir, "posicao.txt")), "DialogTestMode must not persist Radar position");
  }
  WpfDialogs.OnDialogOpened = null;
  Console.WriteLine("PASS standalone WPF modeless ore selector lifecycle, singleton, Esc, mask, persistence failure and close");
 }

 static void TestStandaloneWorldProfileAndImport() {
  var prefsDir = Path.Combine(Session.DataRoot, "GeoScan");
  Directory.CreateDirectory(prefsDir);
  var legacy = Path.Combine(prefsDir, "ultima-morte.csv");

  using (var radar = CreateStandaloneRadar()) {
   var handle = radar.Handle;
   radar.Sample(ParseRows(LiveFrame));

   // Cancel with Esc keeps temporary profile
   WpfDialogs.OnDialogOpened = w => {
    var box = FindAll<TextBox>(w).FirstOrDefault();
    Assert(box != null && ReferenceEquals(Keyboard.FocusedElement, box), "World input must have initial focus");
    box.Text = "NaoSalvar";
    SendEscape(w);
   };
   InvokeMethod(radar, "ChooseWorld", false);
   Assert(radar.Profile == "Temporário", "Esc cancel must keep Temporário profile");

   // Generation change while dialog is open must block activation
   string guardError = null;
   WpfDialogs.OnDialogOpened = w => {
    var box = FindAll<TextBox>(w).First();
    box.Text = "Bloqueado";
    radar.Discontinuity();
    ClickButton(FindButton(w, "Ativar perfil"));
    Pump(20);
    guardError = string.Join(" ", FindAll<TextBlock>(w).Select(t => t.Text));
    SendEscape(w);
   };
   InvokeMethod(radar, "ChooseWorld", false);
   Assert(guardError != null && guardError.Contains("A leitura mudou"), "Generation guard did not block stale ChooseWorld");
   Assert(radar.Profile == "Temporário", "Stale ChooseWorld must not bind world");

   // Accept live profile
   radar.Sample(ParseRows(LiveFrame));
   WpfDialogs.OnDialogOpened = w => {
    var box = FindAll<TextBox>(w).First();
    box.Text = "MundoTeste";
    ClickButton(FindButton(w, "Ativar perfil"));
   };
   InvokeMethod(radar, "ChooseWorld", false);
   Assert(radar.Profile == "MUNDOTESTE", "ChooseWorld did not bind MUNDOTESTE, got " + radar.Profile);

   // Invalid dimension (3) must be rejected in BOTH ChooseWorld(true) and Bind(..., import: true)
   File.WriteAllText(legacy, "death,10,20,30,3");
   string invalidDimNotice = null;
   WpfDialogs.OnDialogOpened = w => {
    invalidDimNotice = string.Join(" ", FindAll<TextBlock>(w).Select(t => t.Text));
    ClickButton(FindButton(w, "OK"));
   };
   InvokeMethod(radar, "ChooseWorld", true);
   Assert(invalidDimNotice != null && invalidDimNotice.Contains("Morte antiga inválida."), "Invalid dimension not rejected by ChooseWorld");

   bool bindRejected = false;
   try { radar.Bind("OutroMundo", radar.Generation, true); }
   catch (InvalidDataException) { bindRejected = true; }
   Assert(bindRejected, "Radar.Bind must also reject dimension outside 0..2");

   // Valid legacy death import preserves original file, notifies with dialog owner, does not auto-switch active profile
   const string validLegacy = "death,11,64,-22,0";
   File.WriteAllText(legacy, validLegacy);
   Window profileWin = null;
   Window importNoticeOwner = null;
   string importNoticeText = null;
   WpfDialogs.OnDialogOpened = w => {
    if (w.Title == "GeoScan · Perfil do mundo") {
     profileWin = w;
     var box = FindAll<TextBox>(w).First();
     box.Text = "MundoImport";
     ClickButton(FindButton(w, "Importar cópia"));
    } else if (w.Title == "GeoScan · Perfil") {
     importNoticeOwner = w.Owner;
     importNoticeText = string.Join(" ", FindAll<TextBlock>(w).Select(t => t.Text));
     ClickButton(FindButton(w, "OK"));
    }
   };
   InvokeMethod(radar, "ChooseWorld", true);
   Assert(importNoticeText != null && importNoticeText.Contains("Cópia importada em MUNDOIMPORT"), "Missing import confirmation notice");
   Assert(ReferenceEquals(importNoticeOwner, profileWin), "Import notice must be owned by profile dialog");
   Assert(File.Exists(legacy) && File.ReadAllText(legacy) == validLegacy, "Original ultima-morte.csv must be preserved");
   var importedDeath = new Places(prefsDir, "MundoImport", 0).Death;
   Assert(File.Exists(importedDeath) && File.ReadAllText(importedDeath).Trim() == validLegacy, "Imported death file missing or mismatched");
   Assert(radar.Profile == "MUNDOTESTE", "Import must not auto-activate target profile");
   radar.Close();
  }
  WpfDialogs.OnDialogOpened = null;
  Console.WriteLine("PASS standalone WPF WorldProfile modal, Esc cancel, generation guard, dim 0..2 and legacy import");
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
   Assert(GetMember(radar, "tray") == null, "Unified DialogTestMode must not create tray");
   Assert(GetMember(radar, "engine") == null && GetMember(radar, "reader") == null, "Unified DialogTestMode must not start Radar reader");
   Assert(GetMember(fauna, "engine") == null && GetMember(fauna, "reader") == null, "Unified DialogTestMode must not start Fauna reader");
   Assert(!((DispatcherTimer)GetMember(u, "timer")).IsEnabled, "Unified DialogTestMode must not start Unified timer");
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

 static void TestStandaloneFaunaSaveErrorNotice() {
  var faunaDir = Path.Combine(Session.DataRoot, "GeoScanFauna");
  Directory.CreateDirectory(faunaDir);
  var faunaPrefs = Path.Combine(faunaDir, "animais.txt.v1");
  File.WriteAllText(faunaPrefs, "");
  string title = null, body = null;
  WpfDialogs.OnDialogOpened = w => {
   title = w.Title;
   body = string.Join(" ", FindAll<TextBlock>(w).Select(t => t.Text));
   ClickButton(FindButton(w, "OK"));
  };
  using (var f = new Fauna()) {
   var handle = f.Handle;
   f.Show();
   Pump(30);
   Assert(GetMember(f, "engine") == null && GetMember(f, "reader") == null, "Fauna DialogTestMode must not start reader");
   var filterBtn = f.Controls.OfType<Forms.Button>().FirstOrDefault(b => b.Text == "Espécies");
   Assert(filterBtn != null, "Fauna Espécies button not found");
   filterBtn.PerformClick(); // opens inline species list; button text becomes "Aplicar"
   using (new FileStream(faunaPrefs, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
    filterBtn.PerformClick(); // tries to save -> triggers IOException -> WPF notice
   }
   Assert(title == "GeoScan · Fauna" && body != null && body.Contains("Erro salvando seleção."), "Expected Fauna WPF save error notice, got " + title + " / " + body);
   f.Close();
  }
  WpfDialogs.OnDialogOpened = null;
  Console.WriteLine("PASS standalone Fauna WPF save error notice");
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
   var unusedHandle = embeddedRadar.Handle;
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
   TestStandaloneOreSelectorLifecycle();
   TestStandaloneWorldProfileAndImport();
   TestUnifiedExitNoticesAndModalFlow();
   TestUnifiedHostLifecycle();
   TestStandaloneFaunaSaveErrorNotice();
   TestSessionErrorNotice();
   Console.WriteLine("PASS all WPF dialog STA regression tests");
  } finally {
   WpfDialogs.DialogTestMode = false;
   WpfDialogs.OnDialogOpened = null;
   WpfDialogs.LastActivated = null;
  }
 }
}
