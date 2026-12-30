#include "output.h"
#include <algorithm>
#include <array>
#include <chrono>
#include <cmath>
#include <cstdint>
#include <cstdio>
#include <map>
#include <string>
#include <thread>
#include <vector>
#include <windows.h>
using A = uintptr_t;
HANDLE p;
bool rd(A a, void *d, size_t n) {
  if(a<65536||a>0x7fffffffffffULL||n>0x800000000000ULL-a)return false;
  SIZE_T k;
  return ReadProcessMemory(p, (void *)a, d, n, &k) && k == n;
}
bool openGame(int pid) {
  p = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ, FALSE, pid);
#define GS_WIDE2(s) L##s
#define GS_WIDE(s) GS_WIDE2(s)
#define GS_STR2(s) #s
#define GS_STR(s) GS_STR2(s)
  wchar_t package[256]{};
  UINT32 size=256;
  auto name=reinterpret_cast<LONG(WINAPI *)(HANDLE,UINT32 *,PWSTR)>(
      GetProcAddress(GetModuleHandleW(L"kernel32.dll"),"GetPackageFullName"));
  return p && name && name(p,&size,package)==0 &&
      !wcscmp(package,GS_WIDE(GS_STR(GEOSCAN_PACKAGE)));
}
template <class F> void visit(F f) {
  MEMORY_BASIC_INFORMATION m{};
  size_t total = 0;
  std::vector<char> buf(1048576 + 192);
  for (A a = 0;
       VirtualQueryEx(p, (void *)a, &m, sizeof m) && total < 2500000000ULL;) {
    A b = (A)m.BaseAddress;
    a = b + m.RegionSize;
    if (a <= b)
      break;
    if (m.State != MEM_COMMIT || m.Type != MEM_PRIVATE ||
        m.Protect != PAGE_READWRITE)
      continue;
    for (; b < a; b += 1048576) {
      auto n = std::min(a - b, buf.size());
      total += n;
      if (rd(b, buf.data(), n))
        f(b, buf.data(), n);
    }
  }
}
bool box(float *v) {
  return fabsf(v[4] - v[1] - 1.8f) < .001f &&
         fabsf(v[3] - v[0] - .6f) < .001f && fabsf(v[5] - v[2] - .6f) < .001f &&
         fabsf(v[1]) < 400;
}
static bool isValidBlockId(const std::string &text) {
  if (!text.starts_with("minecraft:") || text.size() < 11 || text.size() > 64) {
    return false;
  }
  return text.find_first_not_of("abcdefghijklmnopqrstuvwxyz_0123456789", 10) ==
         std::string::npos;
}

static std::string blockName(HANDLE p, A entry) {
  A object = 0;
  if (!entry || (entry % 8) != 0 || !rd(entry + 13 * 8, &object, 8) ||
      !object || (object % 8) != 0) {
    return {};
  }
  struct Name {
    union {
      char small[16];
      A external;
    };
    size_t length, cap;
  } name{};
  if (!rd(object + 30 * 8, &name, sizeof(name)) || name.length < 11 ||
      name.length > 64 || name.cap < name.length || name.cap > 4096) {
    return {};
  }
  char data[65]{};
  if (name.cap == 15) {
    memcpy(data, name.small, name.length);
  } else if (!rd(name.external, data, name.length)) {
    return {};
  }
  std::string text(data, name.length);
  return isValidBlockId(text) ? text : std::string{};
}

#include <set>
#include <tuple>
using Pos = std::array<int, 3>;
struct Chunk {
  A header, sections;
  int x, z;
};
std::vector<A> players;
std::set<A> pages;
std::vector<Chunk> chunks;
bool bounds(int *d) {
  return d[1] == -64 && d[4] == 319 && std::abs((long long)d[6]) < 1900000 &&
         std::abs((long long)d[7]) < 1900000 && d[0] == 16 * d[6] &&
         d[2] == 16 * d[7] && d[3] == d[0] + 15 && d[5] == d[2] + 15;
}
// Paired camera angles and eye position. Reject stale entries and ambiguous
// poses.
std::set<A> cameras;
std::set<A> cameraPages;
std::set<A> histories;
bool historyShape(const float *v) {
  for (int i = 0; i < 25; i += 5) {
    if (!(fabsf(v[i]) <= 90 && fabsf(v[i + 1]) <= 360 &&
          fabsf(v[i + 2]) < 300000 && fabsf(v[i + 3]) < 500 &&
          fabsf(v[i + 4]) < 300000))
      return false;
    if (i &&
        !(fabsf(v[i + 2] - v[i - 3]) < 5 && fabsf(v[i + 3] - v[i - 2]) < 5 &&
          fabsf(v[i + 4] - v[i - 1]) < 5))
      return false;
  }
  return true;
}
bool currentView(Pos &pos, float &yaw, float &pitch) {
  bool valid = false;
  for (A a : histories) {
    float v[25];
    if (!rd(a, v, sizeof v) || !historyShape(v))
      continue;
    for (int i = 0; i < 25; i += 5) {
      if (fabs(v[i + 2] * 100 - pos[0]) > 5 ||
          fabs((v[i + 3] - 1.62) * 100 - pos[1]) > 5 ||
          fabs(v[i + 4] * 100 - pos[2]) > 5)
        continue;
      if (valid && (fabs(std::remainder(v[i + 1] - yaw, 360.f)) > .1 ||
                    fabs(v[i] - pitch) > .1))
        return false;
      yaw = std::remainder(v[i + 1], 360.f);
      pitch = v[i];
      valid = true;
    }
  }
  return valid;
}
bool cameraShape(float *v) {
  if (v[1] != v[5] || v[3] == 0 ||
      !(fabsf(v[17]) + fabsf(v[18]) + fabsf(v[19]) > .99f &&
        fabsf(v[0]) <= 90 && fabsf(v[1]) <= 360 && fabsf(v[2]) < 300000 &&
        fabsf(v[3]) < 500 && fabsf(v[4]) < 300000 &&
        fabsf(v[0] - v[15]) < .1f && fabsf(v[16]) < 100000 &&
        fabsf(std::remainder(v[1] - v[16], 360.f)) < .1f))
    return false;
  double pitch = v[15] * .01745329252, yaw = v[16] * .01745329252;
  return fabs(v[17] + sin(yaw) * cos(pitch)) < .002 &&
         fabs(v[18] + sin(pitch)) < .002 &&
         fabs(v[19] - cos(yaw) * cos(pitch)) < .002;
}
bool angles(Pos &pos, float &yaw, float &pitch, bool expand = false) {
  if (!expand && currentView(pos, yaw, pitch))
    return true;
  std::map<std::pair<int, int>, int> votes;
  std::set<A> found;
  auto collect = [&](A addr, float *v) {
    if (!cameraShape(v) || fabs(v[2] * 100 - pos[0]) > 5 ||
        fabs((v[3] - 1.62) * 100 - pos[1]) > 5 || fabs(v[4] * 100 - pos[2]) > 5)
      return;
    found.insert(addr);
    int az = int(round(v[1] * 100));
    if (az >= 18000)
      az -= 36000;
    if (az < -18000)
      az += 36000;
    votes[{az, int(round(v[0] * 100))}]++;
  };
  static unsigned samples = 0;
  if (++samples % 3 == 0)
    expand = true;
  if (expand) {
    std::set<A> search;
    for (A page : cameraPages)
      for (int i = -4; i <= 4; ++i)
        search.insert(page + i * 4096);
    for (A page : search) {
      float buf[1024 + 19];
      if (!rd(page, buf, 4096))
        continue;
      int limit = rd(page + 4096, buf + 1024, 76) ? 1024 : 1005;
      for (int i = 0; i < limit; ++i)
        if (buf[i + 1] == buf[i + 5] && fabs(buf[i + 2] * 100 - pos[0]) <= 5)
          collect(page + i * 4, buf + i);
    }
    if (found.size() >= 2) {
      cameras.insert(found.begin(), found.end());
      if (cameras.size() > 256)
        cameras = found;
      for (A a : found)
        if (cameraPages.size() < 96)
          cameraPages.insert(a & ~A(4095));
    }
  } else {
    for (auto a : cameras) {
      float v[20];
      if (rd(a, v, sizeof v))
        collect(a, v);
    }
  }
  int best = 1;
  bool ok = false;
  for (auto [key, n] : votes)
    if (n > best) {
      best = n;
      yaw = key.first / 100.f;
      pitch = key.second / 100.f;
      ok = true;
    } else if (n == best)
      ok = false;
  return ok || (!expand && angles(pos, yaw, pitch, true));
}
#include "localpose.h"
bool position(Pos &pos);
void discover() {
  std::vector<std::pair<A, Pos>> potential;
  localpose::addresses.clear();
  cameras.clear();
  cameraPages.clear();
  histories.clear();
  std::vector<A> rings;
  players.clear();
  pages.clear();
  chunks.clear();
  visit([&](A b, char *buf, size_t n) {
    for (size_t j = 0; j + 32 <= n && j < 1048576; j += 4) {
      if (j + 100 <= n) {
        auto v = (float *)(buf + j);
        if (v[2] != v[3] && fabsf(v[3]) > .001 && v[3] == v[8] &&
            v[2] == v[7] && v[4] == v[9] && !memcmp(v, v + 5, 20) &&
            !memcmp(v, v + 10, 60) && historyShape(v))
          rings.push_back(b + j);
      }
      if (j + 80 <= n && cameraShape((float *)(buf + j))) {
        auto v = (float *)(buf + j);
        potential.push_back(
            {b + j,
             {int(round(v[2] * 100)), int(round((v[3] - 1.62) * 100)),
              int(round(v[4] * 100))}});
      }
      float f[8];
      memcpy(f, buf + j, 32);
      if ((fabsf(f[6] - 1.62f) < .001f || f[6] == .6f) && box(f)) {
        players.push_back(b + j);
        pages.insert((b + j) & ~A(4095));
      }
      if (j % 8)
        continue;
      if(j+sizeof(localpose::Actor)<=n)localpose::collect(b+j,buf+j);
      A v[3];
      memcpy(v, buf + j, 24);
      if (v[1] - v[0] != 2496 || v[2] < v[1] || v[2] - v[1] > 2496 || !v[0])
        continue;
      int d[8];
      if (rd(b + j - 456, d, 32) && bounds(d))
        chunks.push_back({b + j, v[0], d[0], d[2]});
    }
  });
  Pos initial;
  if (position(initial))
    for (auto &[at, k] : potential)
      if (abs(initial[0] - k[0]) <= 5 && abs(initial[1] - k[1]) <= 5 &&
          abs(initial[2] - k[2]) <= 5)
        cameras.insert(at);
  for (A a : cameras)
    cameraPages.insert(a & ~A(4095));
  if (position(initial))
    for (A a : rings) {
      float v[25];
      if (rd(a, v, sizeof v) && historyShape(v) &&
          fabs(v[2] * 100 - initial[0]) <= 5 &&
          fabs((v[3] - 1.62) * 100 - initial[1]) <= 5 &&
          fabs(v[4] * 100 - initial[2]) <= 5)
        histories.insert(a);
    }
}
void refresh() {
  std::set<A> locations(players.begin(), players.end());
  for (auto base : pages)
    for (int offset = -4; offset <= 4; offset++) {
      float v[1032];
      A a = base + 4096 * offset;
      if (!rd(a, v, sizeof v))
        continue;
      for (int i = 0; i < 1024; i++)
        if ((v[i + 6] == .6f || fabsf(v[i + 6] - 1.62f) < .001f) && box(v + i))
          locations.insert(a + i * 4);
    }
  players.assign(locations.begin(), locations.end());
}
bool position(Pos &pos) {
  std::map<Pos, int> votes, eyes;
  for (auto a : players) {
    float v[8];
    if (!rd(a, v, 32) || !box(v) || fabsf(v[0]) > 300000 ||
        fabsf(v[2]) > 300000)
      continue;
    if (fabsf(v[6] - 1.62f) > .001f && (v[6] != .6f || v[7] != 1.8f))
      continue;
    (v[6] == .6f ? votes
                 : eyes)[{int(round((v[0] + .3) * 100)), int(round(v[1] * 100)),
                          int(round((v[2] + .3) * 100))}]++;
  }
  int best = 1;
  bool ok = false;
  for (auto &[k, n] : votes) {
    if (!eyes.count(k))
      continue;
    if (n > best) {
      pos = k;
      best = n;
      ok = true;
    } else if (n == best)
      ok = false;
  }
  return ok;
}
struct Section {
  A at, vt;
  Pos origin;
};
std::vector<Section> nearby(Pos pos, int radius) {
  std::vector<Section> out;
  for (auto c : chunks) {
    if (abs(c.x + 8 - pos[0] / 100) > radius + 8 ||
        abs(c.z + 8 - pos[2] / 100) > radius + 8)
      continue;
    int d[8];
    A a;
    unsigned char q[2496];
    if (!rd(c.header - 456, d, 32) || !bounds(d) || d[0] != c.x ||
        d[2] != c.z || !rd(c.header, &a, 8) || a != c.sections ||
        !rd(a, q, sizeof q))
      continue;
    bool ok = true;
    for (int i = 0; i < 24; i++)
      if (q[i * 104 + 97] != (unsigned char)(i - 4))
        ok = false;
    if (!ok)
      continue;
    for (int i = 0; i < 24; i++) {
      A at, vt;
      memcpy(&at, q + 104 * i + 32, 8);
      if (rd(at, &vt, 8) && vt > 0x700000000000 && vt < 0x800000000000)
        out.push_back({at, vt, {c.x, i * 16 - 64, c.z}});
    }
  }
  return out;
}
int sizeOf(int bits) { return ((4095 / (32 / bits) + 1) * 4 + 7) & ~7; }
std::map<A, std::string> cache;
std::string nameOf(A a) {
  if (!cache.count(a))
    cache[a] = blockName(p, a);
  return cache[a];
}
int infer(Section s) {
  for (int bits : {1, 2, 3, 4, 5, 6, 8}) {
    A t[2];
    if (rd(s.at + 8 + sizeOf(bits), t, 16) && t[0] != t[1] &&
        !nameOf(t[0]).empty() && !nameOf(t[1]).empty())
      return bits;
  }
  return 0;
}
using Blocks = std::map<Pos, std::string>;
// One generation of decoded ore lists. Reuse only after comparing packed cells
// and palette.
struct Saved {
  bool outer=false;int samples = 1;
  std::vector<unsigned> data;
  std::vector<A> entries;
  Blocks ores;
  std::set<Pos> consistent;
  void verifyCell(const Saved& prior,const Pos& cell,const std::string& name){
    // Changes elsewhere in the section do not invalidate this freshly decoded cell.
    auto last=prior.ores.find(cell);
    if(last!=prior.ores.end()&&last->second==name&&(prior.samples>=2||prior.consistent.count(cell)))
      consistent.insert(cell);
  }
};
std::map<std::pair<A, Pos>, Saved> previous;
bool landmark(const std::string &name){
 return name=="minecraft:chest"||name=="minecraft:trapped_chest"||name=="minecraft:reinforced_deepslate"||name=="minecraft:sculk_shrieker"||name=="minecraft:sculk_sensor"||name=="minecraft:mob_spawner";
}
Blocks scan(Pos pos, int radius) {
  decltype(previous) next;

  cache.clear();
  auto list = nearby(pos, radius);
  if (list.empty())
    reportLine("region_unavailable");
  std::map<A, std::map<int, int>> widths;
  for (auto s : list) {
    auto &votes = widths[s.vt];
    if (votes[-1]++ < 18)
      votes[infer(s)]++;
  }
  std::map<std::pair<Pos, std::string>, std::set<A>> hits;
  int decoded = 0;
  // Some sessions have only one client copy of each section. Require three
  // identical snapshots of both packed cells and palette before using it.
  std::map<Pos, std::set<A>> sources;
  std::set<Pos> stable,stableCells;

  for (auto s : list) {
    int bits = 0, best = 1;
    for (auto [k, v] : widths[s.vt])
      if (k >= 0 && v > best) {
        bits = k;
        best = v;
      }
    if (!bits || abs(s.origin[1] + 8 - pos[1] / 100) > radius + 8)
      continue;
    bool outer=abs(s.origin[0]+8-pos[0]/100)>50||abs(s.origin[2]+8-pos[2]/100)>50||abs(s.origin[1]+8-pos[1]/100)>50;
    if(outer && (s.origin[1]>0||pos[1]>6400))continue;
    int per = 32 / bits, mask = (1 << bits) - 1;
    unsigned words[1024];
    A vt;
    if (!rd(s.at, &vt, 8) || vt != s.vt || !rd(s.at + 8, words, sizeOf(bits)))
      continue;
    int high = 0;
    auto index = [&](int i) {
      return int(words[i / per] >> (bits * (i % per))) & mask;
    };
    for (int i = 0; i < 4096; i++)
      high = std::max(high, index(i));
    A entries[256];
    if (!rd(s.at + 8 + sizeOf(bits), entries, 8 * (high + 1)))
      continue;
    auto key = std::make_pair(s.at, s.origin);
    if (next.count(key)) continue;
    auto &saved = next[key];
    auto old = previous.find(key);
    saved.outer=outer;
    if (old != previous.end() && old->second.outer==outer && old->second.data.size() == sizeOf(bits) / 4 &&
        old->second.entries.size() == high + 1 &&
        !memcmp(old->second.data.data(), words, sizeOf(bits)) &&
        !memcmp(old->second.entries.data(), entries, 8 * (high + 1))) {
      saved = std::move(old->second);
      saved.samples = std::min(3, saved.samples + 1);

      for (auto &item : saved.ores)
        hits[item].insert(s.at);
      decoded++;
      continue;
    }
    std::string names[256];
    bool valid = true;
    for (int i = 0; i <= high; i++) {
      names[i] = nameOf(entries[i]);
      if (names[i].empty()) {
        valid = false;
        break;
      }
    }
    if (!valid)
      continue;
    saved.data.assign(words, words + sizeOf(bits) / 4);
    saved.entries.assign(entries, entries + high + 1);
    if(outer && std::none_of(names,names+high+1,landmark)){decoded++;continue;}
    decoded++;
    for (int i = 0; i < 4096; i++) {
      auto &name = names[index(i)];
      if ((outer||(!name.ends_with("_ore") && name != "minecraft:ancient_debris")) && !landmark(name))
        continue;
      Pos xyz = {s.origin[0] + i / 256, s.origin[1] + i % 16,
                 s.origin[2] + i / 16 % 16};
      saved.ores[xyz] = name;
      if(!outer&&old!=previous.end()&&!old->second.outer&&!landmark(name))
        saved.verifyCell(old->second,xyz,name);
      hits[{xyz, name}].insert(s.at);
    }
  }
  for (const auto &[key, snapshot] : next) {
    if (snapshot.data.empty()) continue;
    sources[key.second].insert(key.first);
    if(snapshot.samples >= 3) stable.insert(key.second);
    else stableCells.insert(snapshot.consistent.begin(),snapshot.consistent.end());
  }
  previous.swap(next);
  Blocks out;
  int repeated = 0;
  for (auto &[key, ids] : hits) {
    auto origin = key.first;
    for (int &v : origin) v -= (v % 16 + 16) % 16;
    if (ids.size() >= 2) out[key.first] = key.second;
    else if ((stable.count(origin)||stableCells.count(key.first)) && sources[origin].size() == 1) {
      out[key.first] = key.second;
      ++repeated;
    }
  }
  reportf("validation,%zu,repeated,%d,stable,%zu\n", hits.size(), repeated, stable.size());
  reportf("sections,%zu,decoded,%d,confirmed,%zu\n", list.size(), decoded,
         out.size());
  return out;
}
#ifndef GEOSCAN_POSITION_ONLY
#include "loot.h"
#include "deathpoint.h"
void emitBlocks(Pos pos,const Blocks &blocks,const char *filter=nullptr,std::set<Pos>* listed=nullptr){
      std::map<std::string, std::pair<double, Pos>> nearest;
      for (auto &[k, name] : blocks) {
        double d = std::hypot(k[0] + .5 - pos[0] / 100., k[1] - pos[1] / 100.,
                              k[2] + .5 - pos[2] / 100.);
        if(landmark(name)){
          if(d<=(name=="minecraft:mob_spawner"?166:160) && (name!="minecraft:sculk_sensor"||d<=40))reportf("site,%s,%d,%d,%d,%.2f\n",name.c_str()+10,k[0],k[1],k[2],d);
          continue;
        }
        if (filter && name.find(filter) == std::string::npos)
          continue;
        if (d <= 40 && (!nearest.count(name) || nearest[name].first > d))
          nearest[name] = {d, k};
      }
      for (auto &[name, item] : nearest) {
        auto [d, k] = item;
        if(listed)listed->insert(k);
        reportf("%s,%d,%d,%d,%.2f,dy,%.2f\n", name.c_str(), k[0], k[1], k[2], d,
               k[1] - pos[1] / 100.);
      }
}
#ifndef GEOSCAN_ENGINE
int main(int argc, char **argv) {
  if (argc == 2 && std::string(argv[1]) == "test") {
    int d[] = {-32, -64, 16, -17, 319, 31, -2, 1};
    if (!bounds(d) || sizeOf(3) != 1640 || sizeOf(5) != 2736)
      return 7;
    float view[20] = {};
    view[3] = 80;
    view[19] = 1;
    if (!cameraShape(view))
      return 9;
    view[1] = view[5] = view[16] = -90;
    view[17] = 1;
    view[19] = 0;
    if (!cameraShape(view))
      return 10;
    view[17] = -1;
    if (cameraShape(view))
      return 11;
    view[17] = 1;
    view[16] = 270;
    if (!cameraShape(view))
      return 12;
    view[16] = 269;
    if (cameraShape(view))
      return 13;
    d[3]++;
    return bounds(d) ? 8 : 0;
  }
  if (argc < 2 || !openGame(atoi(argv[1])))
    return 2;
  auto start = GetTickCount64();
  discover();
  reportf("discovery,%llu,columns,%zu,boxes,%zu\n", GetTickCount64() - start,
         chunks.size(), players.size());
  bool continuous = argc > 2 && std::string(argv[2]) == "live";
  int cycles = argc > 2 ? std::clamp(atoi(argv[2]), 1, 9000) : 1;
  for (long long i = 0; continuous || i < cycles; i++) {
    DWORD status;
    if (continuous && (!GetExitCodeProcess(p, &status) || status != STILL_ACTIVE))
      break;
    Pos pos;
    auto t = std::chrono::steady_clock::now();
    float yaw = 0, pitch = 0;
    bool direct=localpose::read(pos,yaw); bool ok=direct || position(pos);
    bool camera = direct || (ok && angles(pos, yaw, pitch));
    // Reads can straddle a game tick. Retry within the current sample
    // without relaxing agreement between independent position records.
    for (int attempt = 0; !camera && attempt < 3; ++attempt) {
      if (!ok && !attempt)
        refresh();
      std::this_thread::sleep_for(std::chrono::milliseconds(18));
      Pos candidate;
      if (position(candidate)) {
        ok = true;
        pos = candidate;
        camera = angles(pos, yaw, pitch);
      }
    }
    static long long retry = 0, missed = 0;
    if (ok && camera)
      missed = 0;
    else
      ++missed;
    if (missed >= 15 && !ok)
      break;
    if (i && i >= retry && (missed >= 5 || (ok && nearby(pos, 8).empty()))) {
      previous.clear();
      reportLine("reindex");
      fflush(stdout);
      discover();
      retry = i + 20;
      direct=localpose::read(pos,yaw); ok=direct || position(pos);
      camera = direct || (ok && angles(pos, yaw, pitch));
    }
    // Confirm abrupt view changes with a second player sample, including turns through zero.
    static bool haveYaw=false;
    static float priorYaw=0;
    if(direct && haveYaw && fabs(std::remainder(yaw-priorYaw,360.f))>80){
      std::this_thread::sleep_for(std::chrono::milliseconds(20));
      Pos check;float second;
      if(localpose::read(check,second)){pos=check;yaw=second;}
    }
    if(camera){priorYaw=yaw;haveYaw=true;}
    if (ok && pos[1]>=-6400 && pos[1]<32000 && !nearby(pos, 8).empty()) {
      reportf("candidates,%zu,rings,%zu\n", cameras.size(), histories.size());
      if (camera)
        reportf("angles,%.2f,%.2f\n", yaw, pitch);
      else
        reportLine("no_angles");
      reportf("player,%.2f,%.2f,%.2f\n", pos[0] / 100., pos[1] / 100.,
             pos[2] / 100.);
      if(direct)deathpoint::report();
      loot::report(pos);
      emitBlocks(pos,scan(pos,160),argc>=4?argv[3]:nullptr);
    } else {
      previous.clear();
      puts("unavailable");
    }
    printf("elapsed_us,%lld\n",
           std::chrono::duration_cast<std::chrono::microseconds>(
               std::chrono::steady_clock::now() - t)
               .count());
    if (fflush(stdout) != 0 || ferror(stdout)) break;
    if (continuous || i + 1 < cycles)
      std::this_thread::sleep_until(t + std::chrono::milliseconds(400));
  }
  CloseHandle(p);
}
#endif
#endif
