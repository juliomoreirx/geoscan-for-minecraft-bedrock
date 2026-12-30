#pragma once
// Bedrock 1.26.71 x64. Follow only the local actor's metadata vector.
// Validate type and property number separately. Byte 9 is padding.
namespace deathpoint {
struct Field {
  A vt;
  unsigned char type, pad;
  unsigned short id;
  int value;
};
static_assert(sizeof(Field) == 16);
bool read(int (&coords)[3], int &dim, bool &died) {
  if (localpose::addresses.size() != 1)
    return false;
  A actor = *localpose::addresses.begin(), table, vec[3], ptr[3], end;
  Pos xyz;
  float yaw;
  if (!localpose::pose(actor, xyz, yaw) || !rd(actor - 0xc0, &table, 8) ||
      !rd(table, vec, sizeof vec) || vec[0] % 8 || vec[1] < vec[0] ||
      vec[1] - vec[0] < 130 * 8 || vec[2] < vec[1] || vec[2] - vec[0] > 4096 ||
      !rd(vec[0] + 127 * 8, ptr, sizeof ptr))
    return false;
  Field f[3];
  int types[] = {6, 2, 0};
  for (int j = 0; j < 3; j++)
    if (!rd(ptr[j], f + j, 16) || f[j].id != 127 + j || f[j].type != types[j])
      return false;
  if ((f[2].value & 255) > 1)
    return false;
  died = (f[2].value & 255) == 1;
  if (!died)
    return true;
  dim = f[1].value;
  return dim >= 0 && dim <= 2 && rd(ptr[0] + 12, coords, 12) &&
         coords[0] == f[0].value &&
         std::abs((long long)coords[0]) <= 30000000 &&
         std::abs((long long)coords[2]) <= 30000000 && coords[1] >= -2048 &&
         coords[1] <= 2048 && rd(actor - 0xc0, &end, 8) && end == table;
}
void report() {
  int v[3], dim;
  bool died;
  if (!read(v, dim, died))
    return;
  if (!died)
    reportLine("death,none");
  else
    reportf("death,%d,%d,%d,%d\n", v[0], v[1], v[2], dim);
}
} // namespace deathpoint
