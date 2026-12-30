#pragma once
#include <future>
namespace loot {
using namespace localpose;
bool item(const Actor &a) {
  return a.first.len == 14 && a.second.len == 14 && a.first.cap == 15 &&
         a.second.cap == 15 && !memcmp(a.first.raw, "minecraft:item", 14) &&
         !memcmp(a.second.raw, "minecraft:item", 14);
}
bool wardenName(const Text &name) {
  if (name.len != 16 || name.cap < 16 || name.cap > 128)
    return false;
  A ptr;
  memcpy(&ptr, name.raw, 8);
  char id[16];
  return rd(ptr, id, 16) && !memcmp(id, "minecraft:warden", 16);
}
bool warden(const Actor &a) {
  return a.first.len == 16 && a.second.len == 16 && a.bounds && a.state &&
         wardenName(a.first) && wardenName(a.second);
}
std::set<A> findItems() {
  std::set<A> out;
  visit([&](A base, char *buf, size_t n) {
    for (size_t i = 0; i + sizeof(Actor) <= n; i += 8)
      if (item(*(Actor *)(buf + i)) || warden(*(Actor *)(buf + i)))
        out.insert(base + i);
  });
  return out;
}
std::string type(A addr) {
  A q, k;
  Text t;
  char id[65]{};
  if (!rd(addr + 0x1e0, &q, 8) || !rd(q, &k, 8) ||
      !rd(k + 0x130, &t, sizeof t) || t.len < 11 || t.len > 64 ||
      t.cap < t.len || t.cap > 256)
    return "unknown";
  if (t.cap == 15)
    memcpy(id, t.raw, t.len);
  else {
    A ptr;
    memcpy(&ptr, t.raw, 8);
    if (!rd(ptr, id, t.len))
      return "unknown";
  }
  return isValidBlockId(id) ? std::string(id + 10) : "unknown";
}
void report(Pos player,const std::set<A>& refs);
void report(Pos player) {
  static std::future<std::set<A>> job;
  static std::set<A> refs;
  static ULONGLONG next = 0;
  static ULONGLONG indexed = 0;
  if (job.valid() &&
      job.wait_for(std::chrono::seconds(0)) == std::future_status::ready) {
    refs = job.get();
    indexed = GetTickCount64();
    next = GetTickCount64() + 1100;
  }
  if (!job.valid() && GetTickCount64() >= next)
    job = std::async(std::launch::async, findItems);
  if (!indexed || GetTickCount64()-indexed>4000)
    return;
  report(player,refs);
}
void report(Pos player,const std::set<A>& refs){
  reportLine("loot_ready");
  std::set<A> seen;
  for (auto a : refs) {
    Actor actor;
    float b[8], s[3];
    if (!rd(a, &actor, sizeof actor))
      continue;
    bool threat = warden(actor);
    if ((!threat && !item(actor)) || !rd(actor.bounds, b, sizeof b) ||
        !rd(actor.state, s, sizeof s))
      continue;
    const double w = threat ? .9 : .25, h = threat ? 2.9 : .25;
    if (!(fabs(b[6] - w) < .01 && fabs(b[7] - h) < .01 &&
          fabs(b[3] - b[0] - w) < .04 && fabs(b[5] - b[2] - w) < .04 &&
          fabs(b[4] - b[1] - h) < .04 &&
          fabs((b[0] + b[3]) * .5 - s[0]) < .12 && fabs(b[1] - s[1]) < .15 &&
          fabs((b[2] + b[5]) * .5 - s[2]) < .12 &&
          std::hypot(s[0] - player[0] * .01, s[1] - player[1] * .01,
                     s[2] - player[2] * .01) < 256) ||
        !seen.insert(actor.bounds).second)
      continue;
    if (threat) {
      reportf("warden,%.2f,%.2f,%.2f\n", s[0], s[1], s[2]);
      continue;
    }
    reportf("drop,%s,%.2f,%.2f,%.2f\n", type(a).c_str(), s[0], s[1], s[2]);
  }
}
} // namespace loot

