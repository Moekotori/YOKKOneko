#include "MinaCalc.h"
#include "MinaCalcHelpers.h"
#include "shared_thumb.h"
#include "section_pressure.h"

#include <algorithm>
#include <cmath>

// One invocation per selected difficulty. No references survive the call.
static_assert(sizeof(NoteInfo) == 8 && NUM_Skillset == 8);

static int measure(const NoteInfo* rows, int count, unsigned keys, float rate,
                   float* scores, float accuracy, float* pressure = nullptr, int capacity = 0) noexcept
{
    if (!rows || !scores || count < 2 || count > 250000 || (keys != 4 && keys != 7)
        || !std::isfinite(rate) || rate <= 0 || GetCalcVersion() != 515)
        return 0;

    try {
        unsigned used = 0;
        std::vector<NoteInfo> notes;
        notes.reserve(count);
        for (int i = 0; i < count; ++i) {
            const auto [bits, time] = rows[i];
            if (!bits || (bits >> keys) || !std::isfinite(time) || time < 0
                || (i && time <= rows[i - 1].rowTime))
                return 0;
            used |= bits;
            notes.push_back({bits, time});
        }
        // Limit the number of half-second work buffers in a background preview.
        if (notes.size() < 2 || notes.back().rowTime / rate > 1800.F)
            return 0;

        const bool reflected = keys == 7 && (used & yokko::SharedThumb::middle)
            && yokko::SharedThumb::orient(notes);
        Calc calc;
        calc.ssr = false;
        calc.debugmode = false;
        calc.keycount = keys;
        const auto result = accuracy > 0
            ? MinaSDCalc(notes, rate, accuracy, keys, &calc)
            : calc.CalcMain(notes, rate, default_score_goal);
        if (result.size() != NUM_Skillset || result[Skill_Overall] <= 0
            || std::any_of(result.begin(), result.end(), [](float v) { return !std::isfinite(v) || v < 0; }))
            return 0;
        if (pressure) return yokko::write_pressure(calc, reflected, pressure, capacity);
        std::copy(result.begin(), result.end(), scores);
        return 1;
    } catch (...) {
        return 0;
    }
}

// Capacity is measured in floats. Return the number of complete half seconds.
extern "C" __declspec(dllexport) int neko_pressure_515_v1(
    const NoteInfo* rows, int count, unsigned keys, float rate, float* output, int capacity) noexcept
{
    if (!output || capacity < 16) return 0;
    float scores[NUM_Skillset]{};
    return measure(rows, count, keys, rate, scores, 0, output, capacity);
}

extern "C" __declspec(dllexport) int neko_msd_515(
    const NoteInfo* rows, int count, unsigned keys, float rate, float* scores) noexcept
{
    return measure(rows, count, keys, rate, scores, 0);
}

extern "C" __declspec(dllexport) int neko_ssr_515(
    const NoteInfo* rows, int count, unsigned keys, float rate, float* scores, float accuracy) noexcept
{
    if (!(accuracy > 0 && accuracy <= 1)) return 0;
    return measure(rows, count, keys, rate, scores, accuracy);
}

// A versioned entry prevents an older DLL from silently dropping the middle
// lane while publishing results into the new 7K cache. Zero requests MSD.
extern "C" __declspec(dllexport) int neko_seven_515_v1(
    const NoteInfo* rows, int count, unsigned keys, float rate, float* scores, float accuracy) noexcept
{
    if (keys != 7 || !(accuracy >= 0 && accuracy <= 1)) return 0;
    return measure(rows, count, keys, rate, scores, accuracy);
}

// One best value per chart and axis. Reuse the same aggregation as MinaCalc.
extern "C" __declspec(dllexport) int neko_player_515(
    const float* charts, int count, float* scores) noexcept
{
    if (!charts || !scores || count <= 0 || GetCalcVersion() != 515) return 0;
    try {
        std::vector<float> axis(count);
        for (int skill = 0; skill < 7; ++skill) {
            for (int i = 0; i < count; ++i) {
                const auto value = charts[static_cast<size_t>(i) * 7 + skill];
                if (!(value >= 0 && value <= max_rating)) return 0;
                axis[i] = value;
            }
            scores[skill] = std::min(max_rating, aggregate_skill(axis, 0.1, 1.05F));
        }
        return 1;
    } catch (...) {
        return 0;
    }
}
