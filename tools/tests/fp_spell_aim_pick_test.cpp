// The first-person spell aim's pick (fp_spell_aim_pick.h): the sight tests are few, and one is kept for the held pick.
// Build: g++ -std=c++20 tools/tests/fp_spell_aim_pick_test.cpp && ./a.out
#include <cassert>
#include <cstdio>
#include <set>
#include <vector>

#include "../../Fable2/src/vfs/src/hooks/fp_spell_aim_pick.h"

using refii::vfs::spell_aim::Candidate;
using refii::vfs::spell_aim::Choose;
using refii::vfs::spell_aim::kSightTests;

namespace {

struct Picked {
  uint32_t entity;
  std::vector<uint32_t> tested;
};

Picked Pick(std::vector<Candidate> list, uint32_t previous, const std::set<uint32_t>& blocked) {
  Picked picked{};
  picked.entity = Choose(
      list.data(), static_cast<int>(list.size()), previous,
      [&](uint32_t entity) {
        picked.tested.push_back(entity);
        return blocked.count(entity) == 0;
      },
      nullptr);
  assert(static_cast<int>(picked.tested.size()) <= kSightTests);
  return picked;
}

}  // namespace

int main() {
  // Four blocked enemies nearer the centre than the held one: it is still looked at, and kept.
  const std::vector<Candidate> crowd = {{1, 1.0f, 5.0f}, {2, 2.0f, 5.0f}, {3, 3.0f, 5.0f}, {4, 4.0f, 5.0f}, {9, 6.0f, 5.0f}};
  const Picked starved = Pick(crowd, 9, {1, 2, 3, 4});
  assert(starved.entity == 9);
  assert(starved.tested.back() == 9);

  // No held pick in the list: all four tests go to the others, so a fourth enemy is found.
  const std::vector<Candidate> four = {{1, 1.0f, 5.0f}, {2, 2.0f, 5.0f}, {3, 3.0f, 5.0f}, {4, 4.0f, 5.0f}};
  assert(Pick(four, 0, {1, 2, 3}).entity == 4);
  assert(Pick(four, 77, {1, 2, 3}).entity == 4);
  // Nor is one reserved for a held pick outside the keeping cone.
  std::vector<Candidate> far_held = four;
  far_held.push_back({9, 20.0f, 5.0f});
  assert(Pick(far_held, 9, {1, 2, 3}).entity == 4);

  // The held one blocked: it is dropped, and its test was its own.
  assert(Pick(crowd, 9, {1, 2, 3, 4, 9}).entity == 0);
  assert(Pick(crowd, 9, {1, 2, 9}).entity == 3);
  // Held tested early (nearest): the rest of the tests are free again.
  assert(Pick(four, 1, {1, 2, 3}).entity == 4);

  // The plain best pick.
  assert(Pick(four, 0, {}).entity == 1);
  assert(Pick(four, 0, {1}).entity == 2);

  // The held one stays unless another is the switch margin nearer the centre.
  assert(Pick({{1, 4.0f, 5.0f}, {9, 6.0f, 5.0f}}, 9, {}).entity == 9);
  assert(Pick({{1, 2.0f, 5.0f}, {9, 6.0f, 5.0f}}, 9, {}).entity == 1);

  std::puts("fp_spell_aim_pick_test: ok");
  return 0;
}
