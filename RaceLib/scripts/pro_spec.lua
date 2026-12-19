name = "Triple Elimination (Pro Spec)"
description = "Three matches scored on points, then a Chase the Ace grand final. 6 to 16 pilots, seeded from qualifying."
author = "CPTVladTepes"

-- Based on the MultiGP 2026 Pro Spec format (rule 7.9.3).
--
-- Rounds 1, 3, 5:  heats of a match, snake seeded from qualifying, then from the previous match.
-- Rounds 2, 4, 6:  match final. Heat winners get in as heats finish, then the best other pilots on laps and time.
-- Round 7:         race off, only if pilots are tied on points for the last grand final seats.
-- Then:            grand final, for the match winners and the best points totals. First to two wins.

MATCH_FINAL_SEATS = 4
GRAND_FINAL_SEATS = 4
POINTS = { 100, 75, 62, 51, 41, 34, 28, 24, 20, 16, 13, 10, 8, 7, 6, 5 }

local MATCHES = 3
local FIRST_FINAL_ROUND = 2 * MATCHES + 1
local WINS_NEEDED = 2

-- Round offset of the nth round of the stage, as the helper functions expect it.
local function offset_of(stage_index)
    return stage_index - get_round_info().stage_index - 1
end

local function result_in(pilot_id, stage_index)
    local info = get_round_by_stage_index(stage_index)
    if info then
        for _, r in ipairs(get_results(pilot_id)) do
            if r.round == info.number then return r end
        end
    end
    return nil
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

-- Finish position in the nth round of the stage, after everyone else if the pilot has no result there.
local function position_in(pilot_id, stage_index)
    local r = result_in(pilot_id, stage_index)
    return r and r.position or math.huge
end

local function ids_of(pilots)
    return map(pilots, function(p) return p.id end)
end

local function contains(list, item)
    for _, i in ipairs(list) do
        if i == item then return true end
    end
    return false
end

-- Compares results of different races: most laps first, then fastest. Pilots who did not start go last,
-- before those without a result.
local function faster(a, b)
    if a == nil or b == nil then return a ~= nil and b == nil end
    if a.laps ~= b.laps then return a.laps > b.laps end
    if a.time == 0 or b.time == 0 then return a.time > 0 and b.time == 0 end
    return a.time < b.time
end

local function race_count(pilot_count, max)
    return math.max(2, math.ceil(pilot_count / max))
end

local function snake(ids, count)
    local races = {}
    for i = 1, count do races[i] = {} end
    for i, id in ipairs(ids) do
        local lane = (i - 1) % (2 * count)
        table.insert(races[lane < count and lane + 1 or 2 * count - lane], id)
    end
    return map(races, function(race) return minimise_channel_change(race) end)
end

-- Pilot ids of a match, from the best heat result to the worst.
local function heat_ranking(match)
    local heats = 2 * match - 1
    local ids = ids_of(get_pilots_in_round(offset_of(heats)))
    return stable_sort(ids, function(a, b) return faster(result_in(a, heats), result_in(b, heats)) end)
end

-- The heat winners, joined by the best other pilots once every heat is finished.
local function match_finalists(match)
    local heats = 2 * match - 1
    local ids = heat_ranking(match)

    local function won_heat(id) return position_in(id, heats) == 1 end
    local finalists = filter(ids, won_heat)
    if all_results_in(offset_of(heats)) then
        for _, id in ipairs(ids) do
            if #finalists < MATCH_FINAL_SEATS and not won_heat(id) then
                table.insert(finalists, id)
            end
        end
    end
    return finalists
end

-- Pilot ids from first to last place of a match, and how many of the first places wait for the final.
-- nil until every heat is finished.
local function match_ranking(match)
    local heats = 2 * match - 1
    local final = 2 * match
    if get_round_by_stage_index(heats) == nil or not all_results_in(offset_of(heats)) then return nil end

    local ids = heat_ranking(match)
    if get_round_by_stage_index(final) and all_results_in(offset_of(final)) then
        return stable_sort(ids, function(a, b) return position_in(a, final) < position_in(b, final) end), 0
    end

    local ranking = match_finalists(match)
    local undecided = #ranking
    for _, id in ipairs(ids) do
        if not contains(ranking, id) then table.insert(ranking, id) end
    end
    return ranking, undecided
end

-- Points known so far: totals by pilot id, points by match then pilot id, and winners of the finished matches.
-- The last value is the least each pilot is sure to have, finalists waiting for their final included.
local function match_scores()
    local totals, by_match, winners, at_least = {}, {}, {}, {}
    for match = 1, MATCHES do
        local ranking, undecided = match_ranking(match)
        if ranking == nil then break end

        by_match[match] = {}
        for place, id in ipairs(ranking) do
            if place > undecided then
                by_match[match][id] = POINTS[place]
                totals[id] = (totals[id] or 0) + POINTS[place]
            end
            at_least[id] = (at_least[id] or 0) + POINTS[math.max(place, undecided)]
        end
        if undecided == 0 and not contains(winners, ranking[1]) then table.insert(winners, ranking[1]) end
    end
    return totals, by_match, winners, at_least
end

-- Returns the pilots sure to be in the grand final, and those tied for its last seats.
local function grand_final_seats()
    local totals, _, winners = match_scores()
    local others = filter(ids_of(get_pilots_in_round(offset_of(2 * MATCHES - 1))), function(id)
        return not contains(winners, id)
    end)
    others = stable_sort(others, function(a, b) return totals[a] > totals[b] end)

    local open = GRAND_FINAL_SEATS - #winners
    local cutoff = others[open] and totals[others[open]]
    local is_tied = others[open + 1] ~= nil and totals[others[open + 1]] == cutoff

    local seated, tied = winners, {}
    for i, id in ipairs(others) do
        if is_tied and totals[id] == cutoff then
            table.insert(tied, id)
        elseif i <= open then
            table.insert(seated, id)
        end
    end
    return seated, tied
end

-- A match winner is always in the grand final, so never in the race off.
local function had_race_off()
    if get_round_by_stage_index(FIRST_FINAL_ROUND) == nil then return false end
    local flown = ids_of(get_pilots_in_round(offset_of(FIRST_FINAL_ROUND)))
    if #flown == 0 then return false end

    local _, _, winners = match_scores()
    for _, id in ipairs(winners) do
        if contains(flown, id) then return false end
    end
    return true
end

-- The pilots sure to be in the grand final, then the best of the race off. nil if the race off is tied.
local function seats_after_race_off()
    local function position(id) return position_in(id, FIRST_FINAL_ROUND) end

    local racers = stable_sort(ids_of(get_pilots_in_round(offset_of(FIRST_FINAL_ROUND))), function(a, b)
        return position(a) < position(b)
    end)
    local seated = filter(grand_final_seats(), function(id) return not contains(racers, id) end)

    local open = GRAND_FINAL_SEATS - #seated
    if racers[open + 1] and position(racers[open]) == position(racers[open + 1]) then
        log("Pro Spec: the race off is tied, fly it again.")
        return nil
    end
    for i = 1, math.min(open, #racers) do table.insert(seated, racers[i]) end
    return seated
end

-- Results of a pilot in the grand final: wins, sum of their places and place in the latest race. nil if not flown.
local function grand_final_score(id, first_round)
    local score = nil
    for stage_index = first_round, get_round_info().stage_index do
        local r = result_in(id, stage_index)
        if r then
            score = score or { wins = 0, places = 0 }
            if r.position == 1 then score.wins = score.wins + 1 end
            score.places = score.places + r.position
            score.last = r.position
        end
    end
    return score
end

-- The first pilot to two wins takes the title. The others are ranked on the lowest sum of places, then on the
-- latest race (rule 7.9.2).
local function is_better_final(a, b)
    local won_a, won_b = a.wins >= WINS_NEEDED, b.wins >= WINS_NEEDED
    if won_a ~= won_b then return won_a end
    if a.places ~= b.places then return a.places < b.places end
    return a.last < b.last
end

function generate(round, pilots, channels, options)
    local index = round.stage_index
    local max = options.max_pilots_per_race

    local is_match_final = index < FIRST_FINAL_ROUND and index % 2 == 0

    -- Leave a round alone once it has started. Only match finals are filled before the last round is finished.
    if has_any_results(0) or (index > 1 and not is_match_final and not all_results_in()) then return nil end

    round.event_type = "Race"

    if index == 1 then
        local count = race_count(#pilots, max)
        if #pilots > #POINTS or count > MATCH_FINAL_SEATS or MATCH_FINAL_SEATS > max or GRAND_FINAL_SEATS > max then
            log("Pro Spec: can't run " .. #pilots .. " pilots with " .. max .. " per race.")
            return nil
        end
        round.name = "Match 1"
        return snake(ids_of(pilots), count)
    end

    if index < FIRST_FINAL_ROUND then
        if is_match_final then
            local match = index / 2
            round.name = "Match " .. match .. " Final"
            return { minimise_channel_change(match_finalists(match)) }
        end

        local match = (index + 1) / 2
        local ranking = match_ranking(match - 1)
        round.name = "Match " .. match
        return snake(ranking, race_count(#ranking, max))
    end

    local first_round = FIRST_FINAL_ROUND
    local finalists
    if index == FIRST_FINAL_ROUND then
        local seated, tied = grand_final_seats()
        if #tied > max then
            log("Pro Spec: " .. #tied .. " pilots are tied for the grand final, too many for one race off.")
            return nil
        end
        if #tied > 0 then
            round.name = "Race Off"
            return { minimise_channel_change(tied) }
        end
        finalists = seated
    else
        local race_off = had_race_off()
        if race_off then first_round = FIRST_FINAL_ROUND + 1 end

        if race_off and index == first_round then
            finalists = seats_after_race_off()
            if finalists == nil then return nil end
        else
            finalists = ids_of(get_pilots_in_round())
            for _, id in ipairs(finalists) do
                if grand_final_score(id, first_round).wins >= WINS_NEEDED then return nil end
            end
        end
    end

    round.name = "Grand Final " .. (index - first_round + 1)
    return { minimise_channel_change(finalists) }
end

-- Time of a pilot in a heat, with the number of laps if they did not finish. nil if the heat is not finished.
local function time_text(id, stage_index, target_laps)
    local result = result_in(id, stage_index)
    if result == nil then return nil end
    if result.time == 0 then return "0L" end
    local time = string.format("%.2f", result.time)
    return result.laps < target_laps and result.laps .. "L " .. time or time
end

-- Heat time and points of every match, by pilot id. "-" if not known yet, "" if the match has not been created.
local function match_columns(ids, by_match, target_laps)
    local columns = {}
    for _, id in ipairs(ids) do columns[id] = {} end

    for match = 1, MATCHES do
        local heats = 2 * match - 1
        local is_created = get_round_by_stage_index(heats) ~= nil and #get_pilots_in_round(offset_of(heats)) > 0
        for _, id in ipairs(ids) do
            local points = by_match[match] and by_match[match][id]
            local time = is_created and time_text(id, heats, target_laps)
            local unknown = is_created and "-" or ""
            table.insert(columns[id], time or unknown)
            table.insert(columns[id], points and tostring(points) or unknown)
        end
    end
    return columns
end

function standings(pilots, options)
    local totals, by_match, _, at_least = match_scores()
    local columns = match_columns(ids_of(pilots), by_match, options.target_laps)
    local first_round = had_race_off() and FIRST_FINAL_ROUND + 1 or FIRST_FINAL_ROUND

    local scored = map(pilots, function(p)
        return {
            id = p.id, name = p.name,
            total = totals[p.id] or 0, at_least = at_least[p.id] or 0,
            final = grand_final_score(p.id, first_round),
        }
    end)

    scored = stable_sort(scored, function(a, b)
        if a.final and b.final then return is_better_final(a.final, b.final) end
        if a.final or b.final then return a.final ~= nil end
        return a.at_least > b.at_least
    end)

    local rows = {}
    local rank = 1
    for i, s in ipairs(scored) do
        -- Outside the grand final, pilots with the same total share their rank.
        local previous = scored[i - 1]
        if previous and (s.final or previous.final or previous.at_least ~= s.at_least) then rank = i end

        local values = columns[s.id]
        table.insert(values, tostring(s.total))
        table.insert(values, s.final and tostring(s.final.wins) or "")
        table.insert(values, s.final and tostring(s.final.places) or "")
        table.insert(values, ordinal(rank))
        table.insert(rows, { pilot_id = s.id, name = s.name, values = values })
    end

    return { headings = { "Match 1", "P1", "Match 2", "P2", "Match 3", "P3", "Total", "Wins", "Final", "Rank" }, rows = rows }
end
