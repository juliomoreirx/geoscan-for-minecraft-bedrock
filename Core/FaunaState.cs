using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GeoScan.Core {
 internal sealed class FaunaState {
  static readonly string[] ids =
      ("cow sheep pig chicken horse wolf cat bee turtle panda rabbit goat " +
       "donkey fox llama parrot axolotl armadillo camel frog ocelot " +
       "mooshroom mule polar_bear sniffer")
          .Split(' ');

  readonly bool[] selected = Enumerable.Repeat(true, ids.Length).ToArray();
  readonly List<Spot> live = new List<Spot>();
  readonly LossGate gap = new LossGate();
  internal readonly FocusLock Focus = new FocusLock();
  internal int FocusIndex = -1;
  internal string Frame = "";
  internal DateTime Last { get; private set; }
  internal double X, Y, Z, Yaw;
  internal int Count { get { return selected.Length; } }
  internal bool AnySelected { get { return selected.Any(value => value); } }
  internal bool Checked(int i) { return selected[i]; }
  internal void SetChecked(int i, bool value) { selected[i] = value; }

  internal void Load(string[] lines) {
    var saved = FilterConfig.Read(lines, ids);
    for (int i = 0; i < ids.Length; i++)
      selected[i] = saved.Contains(ids[i]);
  }
  internal string Serialize(bool[] values = null) {
    return FilterConfig.Write(ids.Where((id, i) => (values ?? selected)[i]));
  }

  internal void Forget() {
    gap.Clear();
    Focus.Reset();
    memory.Clear();
    sightings.Clear();
    live.Clear();
    Frame = "";
  }
  internal void CheckGap(long now) {
    if (gap.Expired(now)) Forget();
  }
  internal void Timeout(long now) {
    gap.Lost(now);
    Frame = "";
    live.Clear();
  }
  internal void Receive(string line, long now, DateTime sampled) {
    CheckGap(now);
    if (String.IsNullOrEmpty(line)) {
      Focus.Reset();
      Timeout(now);
      return;
    }
    gap.Clear();
    Last = sampled;
    Frame = line;
    live.Clear();
    Remember(line);
  }
  static double N(string s) {
    return double.Parse(s, CultureInfo.InvariantCulture);
  }

  internal sealed class Spot : IFocusTarget {
    public string Key { get; set; }
    public double X, Y, Z;
    public DateTime Seen, Close;
    public int Kind;
    public double Distance(double x, double y, double z) {
      return new Target("animal",X,Y,Z).Distance(x,y,z);
    }
  }
  Dictionary<int, Spot> memory = new Dictionary<int, Spot>();
  internal readonly Dictionary<string, Spot> sightings = new Dictionary<string, Spot>();
  void Remember(string line) {
    var parts = line.Split('|');
    var v = parts[0].Split(',');
    double x = X = N(v[0]), y = Y = N(v[1]), z = Z = N(v[2]);
    Yaw = N(v[3]);
    foreach (var part in parts.Skip(1)) {
      var a = part.Split(',');
      int i = Array.IndexOf(ids, a[0]);
      if (i < 0)
        continue;
      string key = a[0] + "/" + (a.Length > 4 ? a[4] : part);
      var pt = new Spot { Key = key, Kind = i, X = N(a[1]), Y = N(a[2]), Z = N(a[3]),
                          Seen = Last };
      if (pt.Distance(x, y, z) <= 8)
        pt.Close = Last;
      live.Add(pt);
      sightings[key] = pt;
    }
    memory.Clear();
    foreach (var pair in sightings.ToArray()) {
      Spot pt = pair.Value;
      double d = pt.Distance(x, y, z);
      if (d <= 8)
        pt.Close = Last;
      double age = (Last - pt.Seen).TotalSeconds;
      // Keep a brief grace period for missed samples near a target.
      if (age >= 600 || (age >= 2 && pt.Close >= pt.Seen)) {
        sightings.Remove(pair.Key);
        continue;
      }
      Spot best;
      if (!memory.TryGetValue(pt.Kind, out best) ||
          (pt.Seen == Last && best.Seen != Last) ||
          ((pt.Seen == Last) == (best.Seen == Last) &&
           d < best.Distance(x, y, z)))
        memory[pt.Kind] = pt;
    }
  }


  internal IEnumerable<Spot> Visible() {
    return live.Where(pt => FocusIndex >= 0 ? pt.Kind == FocusIndex : selected[pt.Kind]);
  }
  // The standalone window follows the nearest animal without locking its identity.
  internal List<Tuple<double, int, Spot>> Nearest(out Spot target) {
    var rows = Visible().Select(pt => Tuple.Create(pt.Distance(X, Y, Z), pt.Kind, pt)).ToList();
    rows.Sort((a, b) => a.Item1.CompareTo(b.Item1));
    target = rows.Count > 0 ? rows[0].Item3 : Previous();
    return rows;
  }
  Spot Previous() {
    Spot past;
    return FocusIndex >= 0 && memory.TryGetValue(FocusIndex, out past) ? past : null;
  }

  internal sealed class Observation {
    internal List<Spot> Dots;
    internal IEnumerable<IGrouping<int, Spot>> Groups;
    internal Spot Aim, Past;
    internal bool Waiting;
  }
  internal Observation Observe(long now) {
    var result = new Observation { Dots = Visible().ToList() };
    var ordered = result.Dots.OrderBy(pt => pt.Distance(X, Y, Z)).ToList();
    string mode = FocusIndex >= 0 ? "search/" + FocusIndex :
        "list/" + String.Join(",", Enumerable.Range(0, Count).Where(Checked));
    result.Aim = Focus.Pick(mode, ordered, now);
    result.Groups = ordered.OrderByDescending(pt => pt == result.Aim).GroupBy(pt => pt.Kind);
    result.Waiting = Focus.Waiting;
    if (Frame != "" && result.Aim == null && !result.Waiting)
      result.Past = Previous();
    return result;
  }
 }
}
