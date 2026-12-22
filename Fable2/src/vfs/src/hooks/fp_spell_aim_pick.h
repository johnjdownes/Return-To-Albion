// refii — the pick of the first-person spell aim, PURE: no guest call and no guest memory, so the rule
// can be reasoned about on its own (fp_spell_aim.cpp makes the guest calls and feeds it).
//
// GUEST AXES: Z is up. The camera block's top vector at rest is (0, 0, 1) (the SACCamera turns its
// position "about CVector3(0,0,1)", mouse_look.cpp), so a chest is the entity's position plus
// (0, 0, kChestHeight).
#pragma once

#include <algorithm>
#include <cmath>
#include <cstdint>

namespace refii::vfs::spell_aim {

/// Metres: how far from the eye an enemy is looked for.
constexpr float kRange = 30.0f;
/// Metres above the entity's position the spell is aimed at (guest Z up).
constexpr float kChestHeight = 1.0f;
/// Degrees from the view's centre within which an enemy is picked.
constexpr float kPickCone = 10.0f;
/// Degrees within which the pick held so far is kept.
constexpr float kKeepCone = 15.0f;
/// Degrees nearer the centre another enemy must be to take the pick from the held one.
constexpr float kSwitchMargin = 3.0f;
/// The game's own target further than this from the view's centre is the player's choice (a stick pushed
/// hard to the side): the aim does not replace it.
constexpr float kOwnTargetCone = 45.0f;
/// Candidates tested for sight in one tick.
constexpr int kSightTests = 4;
constexpr int kMaxCandidates = 64;

/// A target as the view sees it.
struct Candidate {
  uint32_t entity = 0;
  float angle = 0.0f;     // degrees from the view's centre
  float distance = 0.0f;  // metres from the eye
};

/// The angle in degrees between `forward` (unit) and `to - from`; 180 for a zero or non-finite direction.
inline float AngleDegrees(const float* forward, const float* from, const float* to) {
  const float d[3] = {to[0] - from[0], to[1] - from[1], to[2] - from[2]};
  const float length = std::sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]);
  if (!std::isfinite(length) || length < 1.0e-4f) {
    return 180.0f;
  }
  float cosine = (forward[0] * d[0] + forward[1] * d[1] + forward[2] * d[2]) / length;
  cosine = std::clamp(cosine, -1.0f, 1.0f);
  return std::acos(cosine) * (180.0f / 3.14159265f);
}

/// Normalises `v` in place; false for a non-finite or zero-length vector.
inline bool Normalise(float* v) {
  const float length = std::sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]);
  if (!std::isfinite(length) || length < 1.0e-4f) {
    return false;
  }
  v[0] /= length;
  v[1] /= length;
  v[2] /= length;
  return true;
}

/// Nearer the centre first; the nearer one in distance breaks a tie.
inline bool Nearer(const Candidate& a, const Candidate& b) {
  return a.angle != b.angle ? a.angle < b.angle : a.distance < b.distance;
}

/// The enemy the aim picks. `list` holds every valid enemy within kKeepCone of the centre (sorted here);
/// `previous` is the pick held so far (0 none). `sight(entity)` answers whether the aim point is in view;
/// it is called at most kSightTests times, one of them kept for the held pick while it is in the list: blocked
/// enemies nearer the centre must not use every test and drop a pick that is still in view.
///   - the best is the first by angle within kPickCone that sight passes;
///   - the held pick stays while it is in the list within kKeepCone and in sight, unless the best is at
///     least kSwitchMargin nearer the centre.
/// Returns the pick, 0 for none; `out_angle` takes its angle.
template <typename Sight>
uint32_t Choose(Candidate* list, int count, uint32_t previous, Sight&& sight, float* out_angle) {
  if (out_angle != nullptr) {
    *out_angle = 180.0f;
  }
  if (list == nullptr || count <= 0) {
    return 0;
  }
  std::sort(list, list + count, Nearer);
  int tests = 0;
  // The held pick is in the list and not yet tested: the last test is its own.
  bool held_waiting = false;
  for (int i = 0; previous != 0 && i < count; ++i) {
    held_waiting = held_waiting || (list[i].entity == previous && list[i].angle <= kKeepCone);
  }
  const Candidate* held = nullptr;
  const Candidate* best = nullptr;
  for (int i = 0; i < count; ++i) {
    const Candidate& c = list[i];
    if (c.angle > kKeepCone) {
      break;
    }
    const bool wants_held = previous != 0 && held == nullptr && c.entity == previous;
    const bool wants_best = best == nullptr && c.angle <= kPickCone;
    if (!wants_held && !wants_best) {
      continue;
    }
    if (tests >= kSightTests) {
      break;
    }
    if (wants_held) {
      held_waiting = false;
    } else if (held_waiting && tests >= kSightTests - 1) {
      continue;
    }
    ++tests;
    if (!sight(c.entity)) {
      continue;
    }
    if (wants_held) {
      held = &c;
    }
    if (wants_best) {
      best = &c;
    }
    // Done once the best is known and the held pick (if any) has been looked at: the held one can only be
    // further out than a best found first, so it is still looked for, but nothing else is.
    if (best != nullptr && (previous == 0 || held != nullptr)) {
      break;
    }
  }
  const Candidate* chosen = nullptr;
  if (held != nullptr) {
    chosen = (best != nullptr && best != held && held->angle - best->angle >= kSwitchMargin) ? best : held;
  } else {
    chosen = best;
  }
  if (chosen == nullptr) {
    return 0;
  }
  if (out_angle != nullptr) {
    *out_angle = chosen->angle;
  }
  return chosen->entity;
}

/// The charge level 1..5 a held charge means: the slots charged so far (the manager's +0x16C), floored at one and
/// held to five. Mirrors mod_events.cpp HeldChargeLevel, which answers the same count as the slot 0..4 (this is that + 1).
inline int ChargeLevel(int32_t charged) { return charged < 1 ? 1 : (charged > 5 ? 5 : charged); }

/// The segments to draw, 1..5: the highest slot 0..4 that holds a spell (a byte other than -1) in EITHER row of the
/// manager's slot table (int8 [2][5] at +0x80), plus one; 1 when none holds one. `slots` is the ten bytes, row by row.
inline int Segments(const int8_t* slots) {
  int highest = 0;
  for (int row = 0; row < 2; ++row) {
    for (int slot = 0; slot < 5; ++slot) {
      if (slots[row * 5 + slot] != -1 && slot > highest) {
        highest = slot;
      }
    }
  }
  return highest + 1;
}

/// The layout of the stated word, which Godot/src/Engine/ui/Engine_FirstPersonSpellCue.cs decodes (a test pins the two).
constexpr uint32_t kChargingBit = 1u;
constexpr uint32_t kTargetedBit = 2u;
constexpr uint32_t kLevelShift = 2u;
constexpr uint32_t kSegmentsShift = 5u;
constexpr uint32_t kFullBit = 0x100u;

/// The stated word of keys 27/28: bit 0 charging in first person, bit 1 targeted, bits 2-4 the charge level 1..5, bits
/// 5-7 the segments 1..5, bit 8 fully charged (every tier reached).
inline uint32_t Word(bool targeted, int level, int segments, bool full) {
  return kChargingBit | (targeted ? kTargetedBit : 0u) | (static_cast<uint32_t>(std::clamp(level, 1, 5)) << kLevelShift) |
         (static_cast<uint32_t>(std::clamp(segments, 1, 5)) << kSegmentsShift) | (full ? kFullBit : 0u);
}

/// Whether the game's own target is near enough the view's centre to be replaced.
inline bool OwnTargetReplaceable(float own_angle) { return own_angle < kOwnTargetCone; }

}  // namespace refii::vfs::spell_aim
