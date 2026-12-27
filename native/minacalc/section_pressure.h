#pragma once

#include "MinaCalc.h"
#include <algorithm>
#include <cmath>

namespace yokko {

// One row per calculator interval. Eight interleaved pairs use Skillset order.
// They are local inputs to the rating model, before Chisel and aggregation.
// Slot 0 is the peak of the individual skills, slot 4 the stamina model's base.
inline int write_pressure(const Calc& calc, bool reflected, float* output, int capacity)
{
    constexpr int stride = NUM_Skillset * num_hands;
    if (calc.numitv <= 0 || calc.numitv > capacity / stride) return 0;
    std::fill_n(output, calc.numitv * stride, 0.F);
    const auto clean = [](float n) { return std::isfinite(n) && n > 0 ? n : 0.F; };
    const auto scale = 4.F / static_cast<float>(calc.keycount);
    for (auto hand : both_hands) {
        const auto side = reflected ? 1 - hand : hand;
        const auto& jacks = calc.jack_diff.at(hand);
        auto jack = jacks.begin();
        for (int i = 0; i < calc.numitv; ++i) {
            int rows = calc.itv_size.at(i);
            if (!rows) continue;
            auto* row = output + i * stride + side;
            // Assign jack peaks using the exact row partition of this calc pass.
            auto last = calc.adj_ni.at(i).at(rows - 1).row_time;
            while (jack != jacks.end() && jack->first <= last) {
                auto& value = row[Skill_JackSpeed * num_hands];
                value = std::max(value, clean(jack->second));
                ++jack;
            }
            if (calc.itv_points.at(hand).at(i) <= 0) continue;
            for (auto skill : { Skill_Stream, Skill_Jumpstream, Skill_Handstream, Skill_Chordjack, Skill_Technical }) {
                auto k = skill == Skill_Technical ? 1.F : scale;
                row[skill * num_hands] = clean(calc.base_adj_diff.at(hand).at(skill).at(i) * k);
                auto& stamina = row[Skill_Stamina * num_hands];
                stamina = std::max(stamina, clean(calc.base_diff_for_stam_mod.at(hand).at(skill).at(i) * k));
            }
            for (int skill = 1; skill < NUM_Skillset; ++skill)
                if (skill != Skill_Stamina) row[0] = std::max(row[0], row[skill * num_hands]);
        }
    }
    return calc.numitv;
}

} // namespace yokko
