// refii — header-only property condition tests (`core/property_condition.h`): the value a repair
// bill is worked from falls back to what the building was bought for. Exits non-zero on failure.

#include <cstdint>
#include <cstdio>

#include "core/property_condition.h"

namespace {

int failures = 0;

void Expect(bool ok, const char* what) {
  if (!ok) {
    std::fprintf(stderr, "FAIL: %s\n", what);
    ++failures;
  }
}

}  // namespace

int main() {
  namespace prop = refii::property;
  Expect(prop::RepairValue(1000, 800) == 1000, "the record's value wins when it is above 0");
  Expect(prop::RepairValue(0, 800) == 800, "the bought-for value stands in for a 0 value");
  Expect(prop::RepairValue(-5, 800) == 800, "a negative value counts as unknown");
  Expect(prop::RepairValue(0, 0) == 0, "nothing known is 0");
  Expect(prop::RepairValue(0, -3) == 0, "a negative bought-for is 0");

  // The player's case: +44 read 0, so the old bill was 0 at every condition.
  Expect(prop::RepairCost(0, 0.0f) == 0, "a bill from value 0 is 0");
  Expect(prop::RepairCost(prop::RepairValue(0, 800), 0.0f) == 200, "a 800 building at 0% costs 200");
  Expect(prop::RepairCost(prop::RepairValue(0, 800), 1.0f) == 0, "nothing to pay at full condition");

  if (failures == 0) {
    std::puts("property_condition_test: ok");
  }
  return failures == 0 ? 0 : 1;
}
