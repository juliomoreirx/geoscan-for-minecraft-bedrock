#include "../src/acquisition/continuity.h"
#include <cstdio>
#include <set>
int main() {
  std::set<int> none, a{1, 2}, b{2, 3}, c{7};
  if (worldChanged(a, none) || worldChanged(none, a) || worldChanged(a, b) || !worldChanged(a, c))
    return 1;
  if (columnsWithin(8, 8, 1).size() != 1 || columnsWithin(0, 0, 1).size() != 4)
    return 2;
  auto around = columnsWithin(-40.5, 100.5, 40);
  if (around.size() < 25 || around.size() > 36)
    return 3;
  std::puts("continuity OK");
  return 0;
}
