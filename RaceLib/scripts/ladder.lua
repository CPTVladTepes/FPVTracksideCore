name = "Ladder"
description = "Groups by level. After each round, the last of a group swaps with the first of the group below. Stop when you want."
author = "CPTVladTepes"

-- Race 1 is the strongest group. A pilot scores their place in the round: the pilots in the groups above, plus
-- their position in the race. The lowest total wins.
--
-- The next round is always prepared. Remove it to end the stage, the standings are valid after any round.

-- Round offset of the nth round of the stage, as the helper functions expect it.
local function offset_of(stage_index)
    return stage_index - get_round_info().stage_index - 1
end

-- Sorted copy of a list. before(a, b) tells if a goes first, equal items keep their order.
local function stable_sort(list, before)
    local sorted = {}
    for _, item in ipairs(list) do
        local i = #sorted
        while i > 0 and before(item, sorted[i]) do
            sorted[i + 1] = sorted[i]
            i = i - 1
        end
        sorted[i + 1] = item
    end
    return sorted
end

-- Groups of pilot ids of the nth round of the stage, strongest first.
local function groups_in(stage_index)
    local offset = offset_of(stage_index)
    local groups = {}
    for _, p in ipairs(get_pilots_in_round(offset)) do
        local number = get_race_number(p.id, offset)
        while #groups < number do table.insert(groups, {}) end
        table.insert(groups[number], p.id)
    end
    return groups
end

local function is_finished(group, offset)
    return #group > 0 and has_result(group[1], offset)
end

-- Splits pilots in order, the larger groups at the top.
local function split_by_level(pilots, count)
    local groups = {}
    local first = 1
    for i = 1, count do
        local size = math.ceil((#pilots - first + 1) / (count - i + 1))
        groups[i] = {}
        for j = first, first + size - 1 do table.insert(groups[i], pilots[j].id) end
        first = first + size
    end
    return groups
end

-- Places of a round by pilot id, for the groups that have finished.
local function places_in(stage_index)
    local offset = offset_of(stage_index)
    local places = {}
    local above = 0
    for _, group in ipairs(groups_in(stage_index)) do
        if is_finished(group, offset) then
            for _, id in ipairs(group) do places[id] = above + get_position(id, offset) end
        end
        above = above + #group
    end
    return places
end

-- Lowest total first, then best round, then best latest round. Returns nil if they are tied.
local function is_better(a, b)
    if a.total ~= b.total then return a.total < b.total end
    if a.best ~= b.best then return a.best < b.best end
    for i = #a.places, 1, -1 do
        if a.places[i] ~= b.places[i] then return a.places[i] < b.places[i] end
    end
    return nil
end

-- Scores of the pilots over the first rounds of the stage, from first to last. Tied pilots keep their order.
local function scores_after(rounds, ids)
    local columns = {}
    for i = 1, rounds do columns[i] = places_in(i) end

    local scored = map(ids, function(id)
        local s = { id = id, total = 0, best = math.huge, places = {} }
        for i, places in ipairs(columns) do
            local place = places[id] or #ids
            s.places[i] = place
            s.total = s.total + place
            s.best = math.min(s.best, place)
        end
        return s
    end)
    return stable_sort(scored, is_better)
end

-- Pilot ids in seeding order.
local function seeding()
    local ids = {}
    for _, group in ipairs(groups_in(1)) do
        for _, id in ipairs(group) do table.insert(ids, id) end
    end
    return ids
end

-- Groups of the next round, with the pilots whose place is already known.
local function swap_neighbours(last_round)
    local groups = groups_in(last_round)
    local next_groups, moving = {}, {}
    for i = 1, #groups do next_groups[i], moving[i] = {}, {} end

    -- Pilots who did not start share their position: the ranking before the round decides who moves.
    local rank = {}
    for i, s in ipairs(scores_after(last_round - 1, seeding())) do rank[s.id] = i end

    local function finished_before(a, b)
        local place_a, place_b = get_position(a), get_position(b)
        if place_a ~= place_b then return place_a < place_b end
        return (rank[a] or math.huge) < (rank[b] or math.huge)
    end

    for i, group in ipairs(groups) do
        if is_finished(group, -1) then
            local ranking = stable_sort(group, finished_before)
            for place, id in ipairs(ranking) do
                if place == 1 and i > 1 then
                    table.insert(moving[i - 1], id)
                elseif place == #ranking and i < #groups then
                    table.insert(moving[i + 1], id)
                else
                    table.insert(next_groups[i], id)
                end
            end
        end
    end

    -- Pilots who stay come first to keep their channel, those who join them take the channels left.
    for i, group in ipairs(groups) do
        if is_finished(group, -1) then
            for _, id in ipairs(moving[i]) do table.insert(next_groups[i], id) end
        end
    end
    return next_groups
end

function generate(round, pilots, channels, options)
    if has_any_results(0) then return nil end

    round.event_type = "Race"
    round.name = "Ladder " .. round.stage_index

    if round.stage_index == 1 then
        local count = math.max(2, math.ceil(#pilots / options.max_pilots_per_race))
        return split_by_level(pilots, count)
    end
    return swap_neighbours(round.stage_index - 1)
end

function standings(pilots, options)
    local headings, columns = {}, {}
    local finished = 0
    for i = 1, get_round_info().stage_index do
        if has_any_results(offset_of(i)) then
            table.insert(headings, "R" .. i)
            table.insert(columns, places_in(i))
            if all_results_in(offset_of(i)) then finished = #columns end
        end
    end

    -- Only finished rounds count, so pilots are compared on the same number of races.
    local names = {}
    for _, p in ipairs(pilots) do names[p.id] = p.name end
    local scored = scores_after(finished, map(pilots, function(p) return p.id end))

    local rows = {}
    local rank = 1
    for i, s in ipairs(scored) do
        if i > 1 and is_better(scored[i - 1], s) then rank = i end

        local values = map(columns, function(places) return places[s.id] and tostring(places[s.id]) or "-" end)
        table.insert(values, finished > 0 and tostring(s.total) or "-")
        table.insert(values, finished > 0 and ordinal(rank) or "-")
        table.insert(rows, { pilot_id = s.id, name = names[s.id], values = values })
    end

    table.insert(headings, "Total")
    table.insert(headings, "Rank")
    return { headings = headings, rows = rows }
end
