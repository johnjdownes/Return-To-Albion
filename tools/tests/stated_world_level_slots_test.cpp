// c++ -std=c++20 -I src/runtime/include -I tools/tests/stub tools/tests/stated_world_level_slots_test.cpp && ./a.out
// The level table in stated_world.cpp: a slot is held from a manager's up to its down, so a game per
// manager never runs the table out; with every slot held, a ninth manager's up is not recorded.
#include "../../src/runtime/src/core/stated_world.cpp"

#include <cstdio>
#include <cstdlib>

extern "C" uint32_t refii_bridge_guest_frame(void) { return 0u; }

// Link stubs: stated_world.cpp also calls the FX, lighting, morph, drunk and world-twin bridge
// hooks; the level-slot rule does not depend on any of them, so they are no-ops here.
extern "C" {
int32_t refii_bridge_is_classic_renderer(void) { return 0; }
void refii_bridge_lighting_clear(void) {}
void refii_bridge_morph_clear(void) {}
void refii_bridge_world_twin_entities_clear(void) {}
void refii_bridge_drunk_clear(void) {}
void refii_bridge_fx_ev_create(uint32_t, uint32_t, uint32_t, uint32_t, uint32_t) {}
void refii_bridge_fx_ev_scene(uint32_t, uint32_t) {}
void refii_bridge_fx_ev_transform_xyz(uint32_t, const float*, const float*, uint32_t) {}
void refii_bridge_fx_ev_attach(uint32_t, uint32_t, uint32_t, uint32_t) {}
void refii_bridge_fx_ev_color(uint32_t, float, float, float) {}
void refii_bridge_fx_ev_alpha(uint32_t, float) {}
void refii_bridge_fx_ev_scale(uint32_t, float) {}
void refii_bridge_fx_ev_spline(uint32_t, const float*, uint32_t, uint32_t) {}
void refii_bridge_fx_ev_fade(uint32_t, float) {}
void refii_bridge_fx_ev_kill(uint32_t) {}
void refii_bridge_fx_ev_flush(uint32_t) {}
void refii_bridge_fx_ev_saturation_mask(uint32_t) {}
void refii_bridge_fx_ev_scene_kill(uint32_t) {}
void refii_bridge_fx_ev_clear(void) {}
}

static void Check(bool ok, const char* what) {
  if (!ok) {
    std::printf("FAILED: %s\n", what);
    std::exit(1);
  }
}

int main() {
  // A new manager per game, each unloaded before the next: far past the table's size.
  for (uint32_t game = 1u; game <= 40u; ++game) {
    const uint32_t manager = 0x40000000u + game * 0x100u;
    refii_bridge_level_stated(manager, 1);
    Check(refii_bridge_level_is_up(manager) == 1, "a manager's level reads up after its up");
    refii_bridge_level_stated(manager, 0);
    Check(refii_bridge_level_is_up(manager) == 0, "a manager's level reads down after its down");
  }

  // The same manager loading a level again (a level change) takes a slot again.
  refii_bridge_level_stated(0x41000000u, 1);
  refii_bridge_level_stated(0x41000000u, 0);
  refii_bridge_level_stated(0x41000000u, 1);
  Check(refii_bridge_level_is_up(0x41000000u) == 1, "a reload of the same manager reads up");
  refii_bridge_level_stated(0x41000000u, 0);

  // Eight standing at once fill the table; a ninth is not recorded until one goes down.
  for (uint32_t i = 0u; i < kManagers; ++i) {
    refii_bridge_level_stated(0x42000000u + i * 0x100u, 1);
  }
  refii_bridge_level_stated(0x43000000u, 1);
  Check(refii_bridge_level_is_up(0x43000000u) == 0, "a ninth standing manager is not recorded");
  refii_bridge_level_stated(0x42000000u, 0);
  refii_bridge_level_stated(0x43000000u, 1);
  Check(refii_bridge_level_is_up(0x43000000u) == 1, "a freed slot takes the next manager");
  Check(refii_bridge_level_is_up(0x42000100u) == 1, "the others still read up");

  // A down for a manager that holds no slot changes nothing.
  refii_bridge_level_stated(0x44000000u, 0);
  Check(refii_bridge_level_is_up(0x43000000u) == 1, "an unknown down leaves the table alone");

  std::printf("ok\n");
  return 0;
}
