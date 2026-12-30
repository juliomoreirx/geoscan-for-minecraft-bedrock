#pragma once
namespace localpose {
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
std::set<A> addresses;
void collect(A addr, char *ptr) {
  auto &a = *(Actor *)ptr;
  if (a.first.len > 24 && a.first.len <= 128 && a.second.len == a.first.len &&
      a.first.cap >= a.first.len && a.first.cap <= 191 && a.state && a.bounds &&
      a.rot && !(a.bounds % 8)) {
    Pos pos;
    float yaw;
    if (pose(addr, pos, yaw))
      addresses.insert(addr);
  }
}
bool read(Pos &pos, float &yaw) {
  int n = 0;
  for (A a : addresses)
    if (pose(a, pos, yaw))
      ++n;
  return n == 1;
}
} // namespace localpose
