#pragma once

#include <bit>
#include <cstddef>
#include <span>
#include "NoteDataStructures.h"

namespace yokko {

// Keep the physical middle column in the chart. Only hand-specific analysis
// needs to know which thumb played it. One decision covers a whole fast run,
// including interleaved side notes. Times here are unscaled chart seconds.
class SharedThumb {
public:
    static constexpr unsigned middle = 0b0001000;
    static constexpr unsigned fingers = 0b0000111;

    static constexpr unsigned mirror(unsigned x)
    {
        return ((x & 1u) << 6) | ((x & 2u) << 4) | ((x & 4u) << 2) | (x & middle)
            | ((x & 16u) >> 2) | ((x & 32u) >> 4) | ((x & 64u) >> 6);
    }

    // Upstream smooths the two hands in sequence. Use the same orientation
    // for a mirror pair, including its initial tie-break, in a single pass.
    static bool orient(std::span<NoteInfo> rows)
    {
        for (const auto& row : rows) {
            const auto reflected = mirror(row.notes);
            if (row.notes == reflected) continue;
            if (row.notes < reflected) return false;
            for (auto& note : rows) note.notes = mirror(note.notes);
            return true;
        }
        return false;
    }

    unsigned hand(std::span<const NoteInfo> rows, std::size_t first, float rate)
    {
        if (first < next) return owner;

        // Use the same 230 ms repeat threshold as the structural jack detector.
        // Prefer the hand playing fewer simultaneous keys. For an otherwise
        // even split, consider the surrounding half-interval on either side.
        const float gap = 0.230F * rate;
        const float margin = 0.250F * rate;
        auto last = first;
        for (auto i = first + 1; i < rows.size() && rows[i].rowTime - rows[last].rowTime <= gap + 1e-5F; ++i)
            if (rows[i].notes & middle) last = i;
        next = last + 1;

        auto begin = first;
        while (begin && rows[first].rowTime - rows[begin - 1].rowTime <= margin) --begin;
        int chord = 0, nearby = 0;
        for (auto i = begin; i < rows.size() && rows[i].rowTime - rows[last].rowTime <= margin; ++i) {
            const auto bits = rows[i].notes;
            const int load = std::popcount(bits & fingers) - std::popcount(bits & (fingers << 4));
            if ((bits & middle) && i >= first && i <= last) chord += load;
            nearby += load;
        }
        // In a tie retain the previous fingering.
        const int balance = chord != 0 ? chord : nearby;
        if (balance != 0) owner = balance > 0 ? 1u : 0u;
        return owner;
    }

private:
    std::size_t next = 0;
    unsigned owner = 0;
};

} // namespace yokko
