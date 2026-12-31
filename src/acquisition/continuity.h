#pragma once
#include <cmath>
#include <utility>
#include <vector>
// A failed read says nothing about the world: only two non-empty section sets
// with nothing in common prove that continuity was lost.
template <class Set> bool worldChanged(const Set &last, const Set &now) {
  if (last.empty() || now.empty())
    return false;
  for (const auto &item : now)
    if (last.count(item))
      return false;
  return true;
}
// Origins of the 16x16 columns that touch a horizontal radius around a point.
inline std::vector<std::pair<int, int>> columnsWithin(double x, double z, double radius) {
  std::vector<std::pair<int, int>> out;
  for (int cx = int(std::floor((x - radius) / 16)); cx <= int(std::floor((x + radius) / 16)); ++cx)
    for (int cz = int(std::floor((z - radius) / 16)); cz <= int(std::floor((z + radius) / 16)); ++cz) {
      double dx = std::fmax(std::fmax(cx * 16 - x, x - (cx * 16 + 16)), 0.0);
      double dz = std::fmax(std::fmax(cz * 16 - z, z - (cz * 16 + 16)), 0.0);
      if (dx * dx + dz * dz <= radius * radius)
        out.push_back({cx * 16, cz * 16});
    }
  return out;
}
