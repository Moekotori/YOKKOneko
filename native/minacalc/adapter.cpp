#include "MinaCalc.h"
#include "MinaCalcHelpers.h"

#include <algorithm>
#include <cmath>

// One invocation per selected difficulty. No references survive the call.
static_assert(sizeof(NoteInfo) == 8 && NUM_Skillset == 8);

extern "C" __declspec(dllexport) int neko_msd_515(
    const NoteInfo* rows, int count, unsigned keys, float rate, float* scores) noexcept
{
    if (!rows || !scores || count < 2 || count > 250000 || (keys != 4 && keys != 7)
        || !std::isfinite(rate) || rate <= 0 || GetCalcVersion() != 515)
        return 0;

    try {
        // v515 omits the odd centre column from both hand masks.
        const unsigned mask = keys == 7 ? 0b1110111u : 0b1111u;
        std::vector<NoteInfo> notes;
        notes.reserve(count);
        for (int i = 0; i < count; ++i) {
            const auto [bits, time] = rows[i];
            if (!bits || (bits >> keys) || !std::isfinite(time) || time < 0
                || (i && time <= rows[i - 1].rowTime))
                return 0;
            if (bits & mask)
                notes.push_back({bits & mask, time});
        }
        // Limit the number of half-second work buffers in a background preview.
        if (notes.size() < 2 || notes.back().rowTime / rate > 1800.F)
            return 0;

        Calc calc;
        calc.ssr = false;
        calc.debugmode = false;
        calc.keycount = keys;
        const auto result = calc.CalcMain(notes, rate, default_score_goal);
        if (result.size() != NUM_Skillset || result[Skill_Overall] <= 0
            || std::any_of(result.begin(), result.end(), [](float v) { return !std::isfinite(v) || v < 0; }))
            return 0;
        std::copy(result.begin(), result.end(), scores);
        return 1;
    } catch (...) {
        return 0;
    }
}
