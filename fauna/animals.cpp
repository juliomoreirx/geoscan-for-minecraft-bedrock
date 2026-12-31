#ifndef GEOSCAN_ENGINE
#define GEOSCAN_POSITION_ONLY
#include "../src/acquisition/locator.cpp"
#endif
#include <future>
struct Text {
  char raw[16];
  A len, cap;
};
struct Actor {
  Text first;
  A pad[3], state, bounds, rot, hash;
  Text second;
};
static_assert(offsetof(Actor, bounds) == 64);
const std::set<std::string> allowed = {
    "cow",    "sheep",     "pig",       "chicken",    "horse",
    "wolf",   "cat",       "bee",       "turtle",     "panda",
    "rabbit", "goat",      "donkey",    "fox",        "llama",
    "parrot", "axolotl",   "armadillo", "camel",      "frog",
    "ocelot", "mooshroom", "mule",      "polar_bear", "sniffer"};
bool candidate(const Actor &a) {
  return a.first.len >= 13 && a.first.len <= 24 &&
         a.first.len == a.second.len && a.state && a.bounds && a.rot &&
         (a.first.cap == 15 || a.first.cap == 31 || a.first.cap == 47) &&
         a.second.cap >= a.first.len && a.second.cap <= 128;
}
std::string name(Text t) {
  char s[25]{};
  A ptr;
  if (t.cap == 15)
    memcpy(s, t.raw, t.len);
  else {
    memcpy(&ptr, t.raw, 8);
    if (!rd(ptr, s, t.len))
      return {};
  }
  if (memcmp(s, "minecraft:", 10))
    return {};
  return std::string(s + 10, t.len - 10);
}
std::string species(const Actor &a) {
  if (!candidate(a))
    return {};
  auto id = name(a.first);
  return allowed.count(id) && id == name(a.second) ? id : "";
}
struct Index {
  std::set<A> animals, local, items;std::vector<Chunk> terrain;
};
bool pose(A address, Pos &pos, float &yaw) {
  Actor a;
  float s[3], b[8], rot[2], again[3];
  if (!rd(address, &a, sizeof a) || a.first.len != a.second.len ||
      a.first.len < 25 || a.first.len > 128 || !rd(a.state, s, sizeof s) ||
      !rd(a.bounds, b, sizeof b) || !rd(a.rot, rot, sizeof rot) ||
      !rd(a.state, again, sizeof again) || memcmp(s, again, sizeof s))
    return false;
  if (!(fabs(s[0]) < 300000 && fabs(s[2]) < 300000 && fabs(b[1]) < 500 &&
        fabs(b[6] - .6) < .01 && fabs(b[3] - b[0] - .6) < .04 &&
        fabs(b[5] - b[2] - .6) < .04 && fabs(s[0] - (b[0] + b[3]) * .5) < .04 &&
        fabs(s[2] - (b[2] + b[5]) * .5) < .04 && s[1] - b[1] > .25 &&
        s[1] - b[1] < 1.85 && fabs(rot[0]) <= 91 && fabs(rot[1]) < 100000))
    return false;
  pos = {int(round(s[0] * 100)), int(round(b[1] * 100)),
         int(round(s[2] * 100))};
  yaw = std::remainder(rot[1], 360.f);
  return true;
}
#ifdef GEOSCAN_ENGINE
#include <mutex>
namespace urgent {
 std::mutex gate;
 std::set<A> found;
 void offer(A address){
  std::lock_guard<std::mutex> guard(gate);
  found.insert(address);
 }
 void collect(std::set<A>& out){
  std::lock_guard<std::mutex> guard(gate);
  out.merge(found);found.clear();
 }
 // Revisit a bounded subset of actor pages while the full index runs.
 void refresh(const Index& idx,std::set<A>& out){
  std::set<A> pages;
  for(auto refs:std::initializer_list<const std::set<A>*>{&localpose::addresses,&idx.items,&idx.animals}){
   for(A addr:*refs){
    if(pages.size()>=32)break;
    pages.insert(addr&~A(65535));
   }
  }
  alignas(8) char buf[65536];
  for(A page:pages){
   if(!rd(page,buf,sizeof buf))continue;
   for(size_t i=0;i+sizeof(localpose::Actor)<=sizeof buf;i+=8){
    if(*(A*)(buf+i+16)!=16)continue;
    localpose::Actor a;memcpy(&a,buf+i,sizeof a);
    if(loot::warden(a))out.insert(page+i);
   }
  }
 }
}
#endif
Index indexAnimals(bool fauna=true,bool radar=false) {
  Index result;
  visit([&](A base, char *b, size_t n) {
    for (size_t i = 0; i + sizeof(Actor) <= n; i += 8) {
#ifdef GEOSCAN_ENGINE
      if(radar){
        A region[3];memcpy(region,b+i,24);
        if(region[0]&&region[1]-region[0]==2496&&region[2]>=region[1]&&region[2]-region[1]<=2496){
          int d[8];
          if(rd(base+i-456,d,32)&&bounds(d))result.terrain.push_back({base+i,region[0],d[0],d[2]});
        }
        auto &actor=*(localpose::Actor *)(b+i);
        if(loot::item(actor))result.items.insert(base+i);
        else if(loot::warden(actor)){result.items.insert(base+i);urgent::offer(base+i);}
      }
      if(!fauna)continue;
      if(radar){
        auto &animal=*(Actor *)(b+i);
        if(candidate(animal)&&!species(animal).empty())result.animals.insert(base+i);
        continue;
      }
#endif
      A ptr[3];memcpy(ptr,b+i,24);
      if(ptr[0] && ptr[1]-ptr[0]==2496 && ptr[2]>=ptr[1] && ptr[2]-ptr[1]<=2496){
        int d[8];if(rd(base+i-456,d,32)&&bounds(d))result.terrain.push_back({base+i,ptr[0],d[0],d[2]});
      }
      auto &a = *(Actor *)(b + i);
      if (candidate(a) && !species(a).empty())
        result.animals.insert(base + i);
      if (a.first.len > 24 && a.first.len <= 128 &&
          a.second.len == a.first.len && a.first.cap >= a.first.len &&
          a.first.cap <= 191 && a.state && a.bounds && a.rot &&
          !(a.bounds % 8)) {
        Pos pos;
        float yaw;
        if (pose(base + i, pos, yaw))
          result.local.insert(base + i);
      }
    }
  });
  return result;
}

void faunaReport(const Index &idx,Pos pos,float yaw,std::map<A,unsigned>& tags,unsigned& serial){
      reportf("%.2f,%.2f,%.2f,%.2f", pos[0] * .01, pos[1] * .01, pos[2] * .01,
             yaw);
      std::set<A> seen;
      for (A address : idx.animals) {
        Actor a;
        float b[8], s[3];
        if (!rd(address, &a, sizeof a))
          continue;
        auto id = species(a);
        if (id.empty() || !rd(a.bounds, b, sizeof b) ||
            !rd(a.state, s, sizeof s))
          continue;
        if (!(b[6] > .05 && b[6] < 4 && b[7] > .05 && b[7] < 5 &&
              fabs(b[3] - b[0] - b[6]) < .01 &&
              fabs(b[5] - b[2] - b[6]) < .01 &&
              fabs(b[4] - b[1] - b[7]) < .01 &&
              fabs((b[0] + b[3]) * .5 - s[0]) < .1 && fabs(b[1] - s[1]) < .15 &&
              fabs((b[2] + b[5]) * .5 - s[2]) < .1))
          continue;
        if (seen.insert(a.bounds).second) {
          auto &tag = tags[address];
          if (!tag)
            tag = ++serial;
          reportf("|%s,%.2f,%.2f,%.2f,%u", id.c_str(), s[0], s[1], s[2], tag);
        }
      }
}
#ifndef GEOSCAN_ENGINE
int main(int argc, char **argv) {
  if (argc < 2 || !openGame(atoi(argv[1])))
    return 2;
  SetPriorityClass(GetCurrentProcess(), BELOW_NORMAL_PRIORITY_CLASS);

  auto idx = indexAnimals();
  std::map<A, unsigned> tags;
  unsigned serial = 0;
  std::future<Index> pending;
  auto next = GetTickCount64() + 4000;
  int missed = 0;
  for (int i = 0; argc < 3 || i < atoi(argv[2]); ++i) {
    DWORD code;
    if (!GetExitCodeProcess(p, &code) || code != STILL_ACTIVE)
      break;
    if (pending.valid() && pending.wait_for(std::chrono::seconds(0)) ==
                               std::future_status::ready) {
      idx = pending.get();
      next = GetTickCount64() + 4000;
    }
    if (!pending.valid() && GetTickCount64() > next)
      pending = std::async(std::launch::async, indexAnimals,true,false);
    Pos pos;
    float yaw;
    bool ok = false;
    for (int k = 0; k < 4 && !ok; k++) {
      int count = 0;
      for (A a : idx.local)
        if (pose(a, pos, yaw))
          ++count;
      ok = count == 1;
      if (!ok)
        Sleep(6);
    }
    if(ok){
      bool overworld=false;
      for(const auto &c:idx.terrain){
        if(abs(c.x+8-pos[0]/100)>24||abs(c.z+8-pos[2]/100)>24)continue;
        int d[8];A sections;
        if(rd(c.header-456,d,32)&&bounds(d)&&d[0]==c.x&&d[2]==c.z&&rd(c.header,&sections,8)&&sections==c.sections){overworld=true;break;}
      }
      ok=overworld&&pos[1]>=-6400&&pos[1]<32000;
    }
    if (ok) {
      missed = 0;
      faunaReport(idx,pos,yaw,tags,serial);
    } else if (++missed >= 15) {
      next = 0;

      missed = 0;
    }
    puts("");
    if (fflush(stdout) || ferror(stdout))
      break;
    Sleep(120);
  }
}
#endif
