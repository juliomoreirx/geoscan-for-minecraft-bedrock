using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using FormsIntegration = System.Windows.Forms.Integration;

static class WpfDialogs {
 [DllImport("user32.dll")]
 static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);

 static readonly Dictionary<string, Brush> cache = new Dictionary<string, Brush>();
#if GEOSCAN_VERIFY
 internal static bool DialogTestMode;
 internal static Action<Window> OnDialogOpened;
 internal static Window LastActivated;
#endif

 internal static Brush Ink(string hex) {
  if (SystemParameters.HighContrast) {
   if (hex == "061216" || hex == "0A171D" || hex == "12262C") return SystemColors.WindowBrush;
   return SystemColors.WindowTextBrush;
  }
  Brush b;
  if (!cache.TryGetValue(hex, out b)) {
   b = (Brush)new BrushConverter().ConvertFromString("#" + hex);
   b.Freeze();
   cache.Add(hex, b);
  }
  return b;
 }

 internal static readonly Brush Bg = Ink("0A171D");
 internal static readonly Brush Surface = Ink("12262C");
 internal static readonly Brush Mint = Ink("59F3C5");
 internal static readonly Brush Muted = Ink("96B7C6");
 internal static readonly Brush White = Ink("F4FBF9");
 internal static readonly Brush Warn = Ink("FFC75B");

 internal static TextBlock Text(string s, Brush color, int size) {
  return new TextBlock {
   Text = s,
   Foreground = color,
   FontSize = size,
   VerticalAlignment = VerticalAlignment.Center,
   FontWeight = FontWeights.SemiBold
  };
 }

 internal static Button ActionButton(string text, Action action) {
  var b = new Button {
   Content = text,
   Background = Surface,
   Foreground = White,
   BorderThickness = new Thickness(0),
   Padding = new Thickness(10, 5, 10, 5),
   Margin = new Thickness(2),
   FontSize = 13,
   FontWeight = FontWeights.SemiBold,
   Cursor = Cursors.Hand
  };
  var wrap = new FrameworkElementFactory(typeof(Border));
  wrap.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
  wrap.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
  wrap.SetValue(Border.BorderThicknessProperty, new Thickness(2));
  wrap.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
  b.BorderBrush = SystemParameters.HighContrast ? White : Brushes.Transparent;
  wrap.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
  var content = new FrameworkElementFactory(typeof(ContentPresenter));
  content.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
  var fit = new FrameworkElementFactory(typeof(Viewbox));
  fit.SetValue(Viewbox.StretchDirectionProperty, StretchDirection.DownOnly);
  fit.AppendChild(content);
  wrap.AppendChild(fit);
  b.Template = new ControlTemplate(typeof(Button)) { VisualTree = wrap };
  Action style = () => b.BorderBrush = b.IsKeyboardFocused
   ? (SystemParameters.HighContrast ? SystemColors.HighlightBrush : Warn)
   : b.IsMouseOver ? Mint : SystemParameters.HighContrast ? White : Brushes.Transparent;
  b.IsKeyboardFocusedChanged += delegate { style(); };
  b.MouseEnter += delegate { style(); };
  b.MouseLeave += delegate { style(); };
  b.Click += (o, e) => action();
  return b;
 }

 internal static TextBox Field(string name) {
  var input = new TextBox {
   FontSize = 15,
   Padding = new Thickness(8),
   Margin = new Thickness(0, 3, 0, 10),
   Foreground = White,
   CaretBrush = Mint,
   Background = Surface,
   BorderBrush = Muted
  };
  AutomationProperties.SetName(input, name);
  return input;
 }

 internal static Window DeepestOwned(Window root) {
  if (root == null) return null;
  Window best = null;
  foreach (Window child in root.OwnedWindows) {
   if (!child.IsLoaded || !child.IsVisible) continue;
   var deeper = DeepestOwned(child);
   var candidate = deeper ?? child;
   if (candidate.IsActive) return candidate;
   if (best == null || deeper != null) best = candidate;
  }
  return best;
 }

 internal static void CloseOwned(Window root) {
  if (root == null) return;
  foreach (var child in root.OwnedWindows.Cast<Window>().ToArray()) {
   CloseOwned(child);
   if (child.IsLoaded) child.Close();
  }
 }

 internal static void ActivateWindow(Window w) {
  if (w == null) return;
  if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal;
#if GEOSCAN_VERIFY
  LastActivated = w;
#endif
  w.Activate();
 }

 static bool HasHandle(Window w) {
  return w != null && w.IsLoaded && new WindowInteropHelper(w).Handle != IntPtr.Zero;
 }

 internal static Window CreateWindow(
  string title,
  string heading,
  StackPanel content,
  int width = 450,
  Window wpfOwner = null,
  IntPtr win32Owner = default(IntPtr),
  int zoom = 100,
  bool topmost = false,
  bool manualPosition = false) {
  bool hasWpfOwner = HasHandle(wpfOwner);
  var w = new Window {
   Title = title,
   ShowInTaskbar = !hasWpfOwner && win32Owner == IntPtr.Zero,
   WindowStartupLocation = manualPosition
    ? WindowStartupLocation.Manual
    : hasWpfOwner ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
   ResizeMode = ResizeMode.NoResize,
   Background = Bg,
   Width = width,
   SizeToContent = SizeToContent.Height,
   FontFamily = new FontFamily("Segoe UI"),
   Topmost = !hasWpfOwner && topmost
  };
  if (hasWpfOwner) {
   w.Owner = wpfOwner;
  } else if (win32Owner != IntPtr.Zero) {
   new WindowInteropHelper(w).Owner = win32Owner;
  }
#if PREVIEW
  w.ShowInTaskbar = true;
  w.Owner = null;
  if (!manualPosition) w.WindowStartupLocation = WindowStartupLocation.CenterScreen;
#endif
  content.Margin = new Thickness(20);
  Action applyScale = () => {
   var hwnd = hasWpfOwner ? new WindowInteropHelper(wpfOwner).Handle
    : win32Owner != IntPtr.Zero ? win32Owner
    : new WindowInteropHelper(w).Handle;
   var monitor = hwnd != IntPtr.Zero ? Forms.Screen.FromHandle(hwnd) : Forms.Screen.PrimaryScreen;
   var source = hasWpfOwner ? PresentationSource.FromVisual(wpfOwner) : PresentationSource.FromVisual(w);
   double pixels = source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformToDevice.M11 : 1.0;
   double factor = Math.Min(zoom / 100.0, (monitor.WorkingArea.Width / pixels - 20) / width);
   if (factor <= 0) factor = 1.0;
   w.Width = width * factor;
   content.LayoutTransform = factor == 1.0 ? Transform.Identity : new ScaleTransform(factor, factor);
   w.MaxHeight = Math.Max(160, monitor.WorkingArea.Height / pixels - 10);
  };
  if (hasWpfOwner) applyScale();
  else w.SourceInitialized += delegate { applyScale(); };
  if (!string.IsNullOrEmpty(heading)) {
   var h = Text(heading, Mint, 19);
   h.Margin = new Thickness(0, 0, 0, 14);
   content.Children.Insert(0, h);
  }
  w.Content = new ScrollViewer {
   Content = content,
   VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
   Focusable = false
  };
  w.PreviewKeyDown += (s, e) => {
   if (e.Key == Key.Escape) {
    e.Handled = true;
    w.Close();
   }
  };
#if GEOSCAN_VERIFY
  w.Loaded += delegate {
   var hook = OnDialogOpened;
   if (hook != null) {
    w.Dispatcher.BeginInvoke(new Action(() => {
     var current = OnDialogOpened;
     if (current != null && w.IsLoaded) current(w);
    }), DispatcherPriority.Input);
   }
  };
#endif
  return w;
 }

 internal static void Notice(
  string message,
  string title = "GeoScan",
  Window wpfOwner = null,
  IntPtr win32Owner = default(IntPtr),
  int zoom = 100,
  bool topmost = false) {
  var panel = new StackPanel();
  var body = Text(message ?? "", White, 14);
  body.TextWrapping = TextWrapping.Wrap;
  body.Margin = new Thickness(0, 0, 0, 16);
  panel.Children.Add(body);
  var w = CreateWindow(title, title, panel, 440, wpfOwner, win32Owner, zoom, topmost);
  var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
  var ok = ActionButton("OK", w.Close);
  ok.IsDefault = true;
  ok.IsCancel = true;
  ok.Background = Mint;
  ok.Foreground = Bg;
  ok.MinWidth = 88;
  buttons.Children.Add(ok);
  panel.Children.Add(buttons);
  w.Loaded += delegate { ok.Focus(); };
  w.ShowDialog();
 }

 internal static bool Confirm(
  string message,
  string title = "GeoScan",
  Window wpfOwner = null,
  IntPtr win32Owner = default(IntPtr),
  int zoom = 100,
  bool topmost = false) {
  bool accepted = false;
  var panel = new StackPanel();
  var body = Text(message ?? "", White, 14);
  body.TextWrapping = TextWrapping.Wrap;
  body.Margin = new Thickness(0, 0, 0, 16);
  panel.Children.Add(body);
  var w = CreateWindow(title, title, panel, 440, wpfOwner, win32Owner, zoom, topmost);
  var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right };
  var yes = ActionButton("Sim", () => { accepted = true; w.Close(); });
  yes.MinWidth = 88;
  var no = ActionButton("Não", () => { accepted = false; w.Close(); });
  no.IsDefault = true;
  no.IsCancel = true;
  no.Background = Mint;
  no.Foreground = Bg;
  no.MinWidth = 88;
  buttons.Children.Add(yes);
  buttons.Children.Add(no);
  panel.Children.Add(buttons);
  w.Loaded += delegate { no.Focus(); };
  w.ShowDialog();
  return accepted;
 }

 internal static Window CreateFilterWindow(
  string title,
  string heading,
  string[] labels,
  Func<int, bool> isChecked,
  Action<bool[], Window> onApply,
  bool requireOne,
  string[] dotColors = null,
  bool showCount = false,
  int columns = 3,
  int width = 510,
  Window wpfOwner = null,
  IntPtr win32Owner = default(IntPtr),
  int zoom = 100,
  bool topmost = false,
  bool modeless = false,
  System.Drawing.Rectangle? anchorBounds = null,
  System.Drawing.Rectangle? workingArea = null) {
  var panel = new StackPanel();
  var w = CreateWindow(
   title, heading, panel, width, wpfOwner, win32Owner, zoom, topmost,
   manualPosition: anchorBounds.HasValue && workingArea.HasValue);

  var message = Text("", showCount ? Muted : Warn, 12);
  message.TextWrapping = TextWrapping.Wrap;
  message.Margin = new Thickness(0, 0, 0, 8);
  if (showCount) panel.Children.Add(message);

  var grid = new System.Windows.Controls.Primitives.UniformGrid { Columns = columns };
  var checks = new List<CheckBox>();
  Button save = null;

  Action updateCount = () => {
   if (!showCount) return;
   int n = checks.Count(c => c.IsChecked == true);
   if (save != null && requireOne) save.IsEnabled = n > 0;
   message.Foreground = n == 0 && requireOne ? Warn : Muted;
   message.Text = n == 0 && requireOne
    ? "Escolha pelo menos um minério."
    : n + " de " + checks.Count + " selecionados. A seleção fica salva.";
  };

  for (int i = 0; i < labels.Length; i++) {
   object contentObj = labels[i];
   if (dotColors != null && i < dotColors.Length) {
    var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    var dot = new Ellipse {
     Width = 10,
     Height = 10,
     Fill = Ink(dotColors[i]),
     Margin = new Thickness(0, 0, 7, 0),
     VerticalAlignment = VerticalAlignment.Center
    };
    if (dotColors[i] == "000000") {
     dot.Stroke = Ink("D3DEE4");
     dot.StrokeThickness = 1.25;
    }
    row.Children.Add(dot);
    row.Children.Add(new TextBlock {
     Text = labels[i],
     Foreground = White,
     FontSize = 14,
     VerticalAlignment = VerticalAlignment.Center
    });
    contentObj = row;
   }
   var box = new CheckBox {
    Content = contentObj,
    IsChecked = isChecked(i),
    Foreground = White,
    FontSize = 14,
    Margin = new Thickness(4, 7, 2, 7),
    VerticalContentAlignment = VerticalAlignment.Center
   };
   AutomationProperties.SetName(box, labels[i]);
   box.Checked += delegate { updateCount(); };
   box.Unchecked += delegate { updateCount(); };
   checks.Add(box);
   grid.Children.Add(box);
  }
  panel.Children.Add(grid);
  if (!showCount) panel.Children.Add(message);

  var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
  buttons.Children.Add(ActionButton("Todos", () => checks.ForEach(c => c.IsChecked = true)));
  buttons.Children.Add(ActionButton("Limpar", () => checks.ForEach(c => c.IsChecked = false)));
  var cancel = ActionButton("Cancelar", w.Close);
  cancel.IsCancel = true;
  buttons.Children.Add(cancel);
  save = ActionButton("Aplicar", () => {
   var values = checks.Select(c => c.IsChecked == true).ToArray();
   if (requireOne && !values.Any(v => v)) {
    message.Foreground = Warn;
    message.Text = "Escolha pelo menos um minério.";
    return;
   }
   try {
    onApply(values, w);
   } catch (Exception ex) {
    message.Foreground = Warn;
    message.Text = ex.Message;
   }
  });
  save.IsDefault = true;
  save.Background = Mint;
  save.Foreground = Bg;
  buttons.Children.Add(save);
  panel.Children.Add(buttons);
  updateCount();

  if (anchorBounds.HasValue && workingArea.HasValue) {
   var bounds = anchorBounds.Value;
   var area = workingArea.Value;
   w.SourceInitialized += delegate {
    var source = PresentationSource.FromVisual(w);
    double dpiX = source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformToDevice.M11 : 1.0;
    double dpiY = source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformToDevice.M22 : 1.0;
    int pw = (int)Math.Ceiling((w.ActualWidth > 0 ? w.ActualWidth : w.Width) * dpiX);
    int ph = (int)Math.Ceiling((w.ActualHeight > 0 ? w.ActualHeight : 390) * dpiY);
    int sx = Math.Max(area.Left, Math.Min(area.Right - pw, bounds.Left + (bounds.Width - pw) / 2));
    int sy = Math.Max(area.Top, Math.Min(area.Bottom - ph, bounds.Top + (bounds.Height - ph) / 2));
    w.Left = sx / dpiX;
    w.Top = sy / dpiY;
    SetWindowPos(new WindowInteropHelper(w).Handle, IntPtr.Zero, sx, sy, 0, 0, 0x15);
   };
   w.Loaded += delegate {
    var source = PresentationSource.FromVisual(w);
    double dpiX = source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformToDevice.M11 : 1.0;
    double dpiY = source != null && source.CompositionTarget != null ? source.CompositionTarget.TransformToDevice.M22 : 1.0;
    int pw = (int)Math.Ceiling(w.ActualWidth * dpiX);
    int ph = (int)Math.Ceiling(w.ActualHeight * dpiY);
    int sx = Math.Max(area.Left, Math.Min(area.Right - pw, bounds.Left + (bounds.Width - pw) / 2));
    int sy = Math.Max(area.Top, Math.Min(area.Bottom - ph, bounds.Top + (bounds.Height - ph) / 2));
    SetWindowPos(new WindowInteropHelper(w).Handle, IntPtr.Zero, sx, sy, 0, 0, 0x15);
   };
  }

  w.Loaded += delegate {
   if (checks.Count > 0) checks[0].Focus();
  };

  if (modeless && Application.Current == null) {
   FormsIntegration.ElementHost.EnableModelessKeyboardInterop(w);
  }
  return w;
 }

 internal static Window CreateWorldProfileWindow(
  string title,
  string heading,
  string infoText,
  string acceptText,
  string initialName,
  string[] worlds,
  Action<string, Window> onAccept,
  Window wpfOwner = null,
  IntPtr win32Owner = default(IntPtr),
  int zoom = 100,
  bool topmost = false) {
  var panel = new StackPanel();
  var w = CreateWindow(title, heading, panel, 450, wpfOwner, win32Owner, zoom, topmost);
  var info = Text(infoText, Muted, 13);
  info.TextWrapping = TextWrapping.Wrap;
  info.Margin = new Thickness(0, 0, 0, 8);
  panel.Children.Add(info);
  var input = Field("Nome do mundo");
  if (!string.IsNullOrEmpty(initialName)) input.Text = initialName;
  panel.Children.Add(input);
  var list = new StackPanel();
  if (worlds != null) {
   foreach (string world in worlds) {
    var name = world;
    list.Children.Add(ActionButton(world, () => {
     input.Text = name;
     input.CaretIndex = input.Text.Length;
     input.Focus();
    }));
   }
  }
  panel.Children.Add(new ScrollViewer {
   Content = list,
   MaxHeight = 175,
   VerticalScrollBarVisibility = ScrollBarVisibility.Auto
  });
  var err = Text("", Warn, 13);
  err.TextWrapping = TextWrapping.Wrap;
  panel.Children.Add(err);
  var buttons = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), HorizontalAlignment = HorizontalAlignment.Right };
  var cancel = ActionButton("Cancelar", w.Close);
  cancel.IsCancel = true;
  var save = ActionButton(acceptText, () => {
   try {
    onAccept(input.Text, w);
   } catch (Exception ex) {
    err.Text = ex.Message;
   }
  });
  save.IsDefault = true;
  save.Background = Mint;
  save.Foreground = Bg;
  buttons.Children.Add(cancel);
  buttons.Children.Add(save);
  panel.Children.Add(buttons);
  w.Loaded += delegate {
   input.Focus();
   if (input.Text.Length > 0) input.SelectAll();
  };
  return w;
 }
}
