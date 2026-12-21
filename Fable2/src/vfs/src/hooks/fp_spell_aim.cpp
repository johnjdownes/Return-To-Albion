// refii — a spell charged in the built-in first person is aimed at the enemy nearest the centre of the view.
//
// WHAT IT DOES. While a player's first-person hold states REFII_CAMERA_HOLD_SPELL_AIM (refii_mod.h;
// refii_mod_camera_hold_spell_aim: the hold is first person AND that camera is the one active) and the hero's
// spell manager is charging, each tick this
//   1. reads the view: lhCamera_ScreenBlock run for the player's OWN camera holder (the shipped body, so player
//      two in split screen has their own view): +0 position, +0x20 front (the 0x40-byte block, guest byte order);
//   2. picks the enemy nearest the view's centre (fp_spell_aim_pick.h: a cone, a sight test, hysteresis);
//   3. when the game holds a TARGET (a targeted cast) and no lock does, and that target is within 45 degrees of
//      the centre, hands the pick to the targeting component (component 77 SetTarget, vtable slot 19), the call
//      refii_mod_lock_target makes — without the force-lock byte or the look-at flag, so a held LT is the player's;
//   4. states to the host what the release will do (payload_bridge.h stated values 27..30), for the HUD's cue.
// A charge with no target (an AREA cast) is left alone: it goes round the hero as the game does it.
//
// THE RELEASE. The cast action takes its target from the targeting component when the release ability starts
// (rex_CAbilityActionMagicCast_Start, mod_events.cpp, TU1 0x8298A870). The game's own target search may have moved
// the target since the last tick, so the release entry (FirstPersonSpellAimAtRelease) hands the last tick's pick to
// the component once more, under the same conditions, before the shipped body builds the action. It does not search
// again: it reuses that tick's pick.
//
// THE ADDRESSES IT RELIES ON. The spell manager is component 56 (state int32 at +0x70, 2 charging:
// mod_events.cpp kManagerState, kStateCharging); the targeting component is 77 (GetTarget slot 17, SetTarget slot
// 19: mod_api.cpp). lhCamera_ScreenBlock (out r3, holder r4) is documented in the coop hooks
// (hooks/src/coop_hero_hooks.cpp). The up axis is Z (fp_spell_aim_pick.h).

#include <cmath>
#include <cstdint>
#include <cstring>

#include <rex/logging.h>

#include "core/guest_state.h"
#include "core/payload_bridge.h"
#include "core/refii_mod.h"
#include "fp_spell_aim_pick.h"
#include "hooks/ppc_externs.h"

PPC_EXTERN_FUNC(__imp__rex_lhCamera_ScreenBlock);

namespace refii::vfs {
// mod_commands.cpp: the camera holder lhCamera_ScreenBlock is given for a player.
uint32_t PlayerCameraHolder(uint8_t* base, int32_t player);
}  // namespace refii::vfs

namespace {

namespace pick = refii::vfs::spell_aim;
using refii::mods::CallVirtual;
using refii::mods::Frame;
using refii::mods::LoadF32;
using refii::mods::LoadU32;

constexpr uint32_t kSpellManagerComponent = 56;
constexpr uint32_t kTargetingComponent = 77;
constexpr uint32_t kManagerState = 0x70;
constexpr uint32_t kManagerSlotTable = 0x80;      // int8 [2][5] (mod_events.cpp kManagerSlotTable)
constexpr uint32_t kManagerTier = 0x15C;          // the tier charging now, -1 once every tier is reached
constexpr uint32_t kManagerChargedCount = 0x16C;  // the slots charged so far (mod_events.cpp kManagerChargedCount)
constexpr int32_t kStateCharging = 2;
constexpr uint32_t kGetTargetSlot = 17;
constexpr uint32_t kSetTargetSlot = 19;
constexpr uint32_t kBlockBytes = 0x40;
/// Stated values (payload_bridge.h): bits 27/28 per player (bit 0 charging in first person, bit 1 targeted), target
/// 29/30 per player (the entity the release will use, 0 for an area cast).
constexpr uint32_t kStatedBitsOne = 27;
constexpr uint32_t kStatedTargetOne = 29;
/// A pick last validated this many ticks ago or less is the release's to reuse (it is validated every tick, searched every second).
constexpr uint32_t kPickFreshTicks = 3;

struct Record {
  uint32_t pick = 0;
  float angle = 180.0f;
  uint32_t stamp = 0;
  /// The last tick found the pick a legitimate replacement for (or the game's own target already).
  bool armed = false;
  /// A search has run in this charge.
  bool seeded = false;
  uint32_t said_bits = 0;
  uint32_t said_target = 0;
};

Record g_record[2];
uint32_t g_tick = 0;
uint32_t g_block = 0;
bool g_said_override = false;

void Once(bool& flag, const char* what) {
  if (!flag) {
    flag = true;
    REXLOG_INFO("First-person spell aim: {}", what);
  }
}

bool Plausible(uint32_t at) { return at >= 0x10000u && at < 0xC0000000u; }

void State(int32_t player, uint32_t bits, uint32_t target) {
  Record& r = g_record[player - 1];
  if (r.said_bits != bits) {
    r.said_bits = bits;
    refii_bridge_stated_value(kStatedBitsOne + static_cast<uint32_t>(player - 1), bits);
  }
  if (r.said_target != target) {
    r.said_target = target;
    refii_bridge_stated_value(kStatedTargetOne + static_cast<uint32_t>(player - 1), target);
  }
}

/// The player is not charging a spell in first person (or not held): no pick, nothing stated.
void Forget(int32_t player) {
  Record& r = g_record[player - 1];
  r.pick = 0;
  r.angle = 180.0f;
  r.armed = false;
  r.seeded = false;
  State(player, 0u, 0u);
}

uint32_t TargetOf(PPCContext& ctx, uint8_t* base, uint32_t targeting) {
  PPCContext query = Frame(ctx);
  return CallVirtual(query, base, targeting, kGetTargetSlot) ? query.r3.u32 : 0u;
}

/// The one place the aim writes the target: the targeting component's SetTarget, behind the lock test. A lock (LT
/// held, or a mod's) is the player's own choice and is never replaced.
bool SetTargetUnlocked(PPCContext& ctx, uint8_t* base, int32_t player, uint32_t targeting, uint32_t entity) {
  if (refii_mod_locked_target(&ctx, base, player) != 0) {
    return false;
  }
  PPCContext set = Frame(ctx);
  set.r4.u32 = entity;
  return CallVirtual(set, base, targeting, kSetTargetSlot);
}

/// The view of `player` into `eye` and `forward` (unit); false when it cannot be read.
bool ReadView(PPCContext& ctx, uint8_t* base, int32_t player, float* eye, float* forward) {
  const uint32_t holder = refii::vfs::PlayerCameraHolder(base, player);
  if (!Plausible(holder)) {
    return false;
  }
  if (g_block == 0u) {
    PPCContext alloc = Frame(ctx);
    const uint32_t raw = refii::vfs::CallLhMalloc(alloc, base, kBlockBytes + 16u);
    if (!Plausible(raw)) {
      return false;
    }
    g_block = (raw + 15u) & ~15u;
    std::memset(base + g_block, 0, kBlockBytes);
  }
  PPCContext call = Frame(ctx);
  call.r3.u32 = g_block;
  call.r4.u32 = holder;
  __imp__rex_lhCamera_ScreenBlock(call, base);
  for (int i = 0; i < 3; ++i) {
    eye[i] = LoadF32(base, g_block + 0x00u + 4u * static_cast<uint32_t>(i));
    forward[i] = LoadF32(base, g_block + 0x20u + 4u * static_cast<uint32_t>(i));
    if (!std::isfinite(eye[i]) || !std::isfinite(forward[i])) {
      return false;
    }
  }
  return pick::Normalise(forward);
}

/// Where a spell aimed at `entity` goes: its position raised to the chest.
bool AimPoint(PPCContext& ctx, uint8_t* base, uint32_t entity, float* out) {
  if (refii_mod_entity_position(&ctx, base, entity, out) == 0 || !std::isfinite(out[0]) || !std::isfinite(out[1]) ||
      !std::isfinite(out[2])) {
    return false;
  }
  out[2] += pick::kChestHeight;
  return true;
}

/// Whether `entity` is an enemy of the player's hero that can be aimed at.
bool ValidEnemy(PPCContext& ctx, uint8_t* base, uint32_t entity, uint32_t hero) {
  return entity != 0 && entity != refii_mod_player_hero(base, 1) && entity != refii_mod_player_hero(base, 2) &&
         refii_mod_entity_living(base, entity) != 0 && refii_mod_relation(&ctx, base, entity, hero) == 4;
}

struct Aim {
  uint32_t entity = 0;
  float point[3] = {0.0f, 0.0f, 0.0f};
};

void Tick(PPCContext& ctx, uint8_t* base, int32_t player) {
  if (refii_mod_camera_hold_spell_aim(player) == 0) {
    Forget(player);
    return;
  }
  const uint32_t hero = refii_mod_player_hero(base, player);
  const uint32_t manager = hero != 0u ? refii_mod_component(base, hero, kSpellManagerComponent) : 0u;
  const uint32_t targeting = hero != 0u ? refii_mod_component(base, hero, kTargetingComponent) : 0u;
  if (!Plausible(manager) || !Plausible(targeting) ||
      static_cast<int32_t>(LoadU32(base, manager + kManagerState)) != kStateCharging) {
    Forget(player);
    return;
  }
  Record& r = g_record[player - 1];
  float eye[3];
  float forward[3];
  if (!ReadView(ctx, base, player, eye, forward)) {
    Forget(player);
    return;
  }

  const uint32_t game = TargetOf(ctx, base, targeting);
  const bool locked = refii_mod_locked_target(&ctx, base, player) != 0;

  // The search (entities, aim points, sight) runs every second tick per player, and at once on the first tick of a
  // charge; between searches the last pick is only re-validated (living, an enemy, still near the centre).
  float angle = 180.0f;
  uint32_t chosen = 0u;
  const bool search = !r.seeded || ((g_tick + static_cast<uint32_t>(player)) & 1u) == 0u;
  r.seeded = true;
  if (!search) {
    float point[3];
    if (r.pick != 0u && ValidEnemy(ctx, base, r.pick, hero) && AimPoint(ctx, base, r.pick, point)) {
      const float held = pick::AngleDegrees(forward, eye, point);
      if (held <= pick::kKeepCone) {
        chosen = r.pick;
        angle = held;
      }
    }
  } else {
    uint32_t found[pick::kMaxCandidates];
    const int n = refii_mod_entities_near(&ctx, base, eye, pick::kRange, 1, found, pick::kMaxCandidates);
    pick::Candidate list[pick::kMaxCandidates];
    Aim aims[pick::kMaxCandidates];
    int count = 0;
    for (int i = 0; i < n && count < pick::kMaxCandidates; ++i) {
      Aim aim;
      aim.entity = found[i];
      if (!AimPoint(ctx, base, aim.entity, aim.point)) {
        continue;
      }
      const float off = pick::AngleDegrees(forward, eye, aim.point);
      if (off > pick::kKeepCone || !ValidEnemy(ctx, base, aim.entity, hero)) {
        continue;
      }
      const float dx = aim.point[0] - eye[0];
      const float dy = aim.point[1] - eye[1];
      const float dz = aim.point[2] - eye[2];
      aims[count] = aim;
      list[count] = pick::Candidate{aim.entity, off, std::sqrt(dx * dx + dy * dy + dz * dz)};
      ++count;
    }

    chosen = pick::Choose(
        list, count, r.pick,
        [&](uint32_t entity) {
          for (int i = 0; i < count; ++i) {
            if (aims[i].entity == entity) {
              return refii_mod_line_of_sight(&ctx, base, eye, aims[i].point) != 0;
            }
          }
          return false;
        },
        &angle);

  }

  const bool targeted = game != 0u;
  bool replaceable = false;
  if (targeted && !locked && chosen != 0u) {
    float own[3];
    replaceable = chosen == game || (AimPoint(ctx, base, game, own) &&
                                     pick::OwnTargetReplaceable(pick::AngleDegrees(forward, eye, own)));
  }
  r.pick = chosen;
  r.angle = angle;
  r.stamp = g_tick;
  r.armed = replaceable;

  uint32_t used = game;
  if (replaceable && chosen != game && SetTargetUnlocked(ctx, base, player, targeting, chosen)) {
    used = chosen;
    Once(g_said_override, "a charged spell's target moved to the enemy nearest the centre of the view");
  }
  // The charge for the HUD's cue: its level, the segments the spell column has, and whether every tier is reached.
  int8_t slots[10];
  for (uint32_t i = 0; i < 10u; ++i) {
    slots[i] = static_cast<int8_t>(base[manager + kManagerSlotTable + i]);
  }
  const int level = pick::ChargeLevel(static_cast<int32_t>(LoadU32(base, manager + kManagerChargedCount)));
  const bool full = static_cast<int32_t>(LoadU32(base, manager + kManagerTier)) == -1;
  State(player, pick::Word(targeted, level, pick::Segments(slots), full), targeted ? used : 0u);
}

}  // namespace

namespace refii::vfs {

void PumpFirstPersonSpellAim(PPCContext& ctx, uint8_t* base) {
  ++g_tick;
  for (int32_t player = 1; player <= 2; ++player) {
    Tick(ctx, base, player);
  }
}

/// Before the release ability's shipped body (mod_events.cpp rex_CAbilityActionMagicCast_Start): `entity` is the
/// caster. The last tick's pick goes to the targeting component again when the game has moved its target since,
/// under the same conditions (spell aim on, a target held, no lock, the pick living and an enemy).
void FirstPersonSpellAimAtRelease(PPCContext& ctx, uint8_t* base, uint32_t entity) {
  const int32_t player = refii_mod_player_of(base, entity);
  if ((player != 1 && player != 2) || refii_mod_camera_hold_spell_aim(player) == 0) {
    return;
  }
  const Record& r = g_record[player - 1];
  if (!r.armed || r.pick == 0u || g_tick - r.stamp > kPickFreshTicks) {
    return;
  }
  const uint32_t hero = refii_mod_player_hero(base, player);
  const uint32_t targeting = hero != 0u ? refii_mod_component(base, hero, kTargetingComponent) : 0u;
  if (hero != entity || !Plausible(targeting)) {
    return;
  }
  const uint32_t game = TargetOf(ctx, base, targeting);
  if (game == 0u || game == r.pick || !ValidEnemy(ctx, base, r.pick, hero)) {
    return;
  }
  if (SetTargetUnlocked(ctx, base, player, targeting, r.pick)) {
    Once(g_said_override, "a charged spell's target moved to the enemy nearest the centre of the view");
  }
}

}  // namespace refii::vfs
