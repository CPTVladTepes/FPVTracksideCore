# FPVTrackside Lua Scripting

Scripts are `.lua` files placed in the `scripts/` folder. They appear in the **Add Format → From Script** menu and can be assigned to a stage.

The format gets the pilots in the order of the card its menu was opened from. To seed a format from qualifying, add it from the qualifying results card: added from a round, it gets the pilots in race order.

---

## Script Structure

```lua
name = "My Format"
description = "A short description shown in the menu"

function generate(round, pilots, channels, options)
    -- optionally edit the round
    round.name = "My Custom Round"
    -- build and return races
    return { race1, race2 }
end

function standings(pilots, options)
    -- optional: define this to show a result card after each race
    return {
        headings = { "R1", "R2", "Score" },
        rows = {
            { name = "Alice", values = { "10", "8", "18" } },
            { name = "Bob",   values = {  "8", "9", "17" } },
        }
    }
end
```

`generate()` is called every time a new round is generated. It must return a table of races, where each race is a table of pilot IDs.

`standings()` is optional. When defined, a result card is shown and updated after each race. See [Standings Function](#standings-function) below.

---

## Input: `round`

The round being generated. Read-only fields are informational; writable fields are applied back after `generate()` returns.

```lua
round.number       -- int, read-only. The round number within its event type.
round.stage_index  -- int, read-only. 1-based position of this round within the stage, counting all rounds regardless of event type.
round.name         -- string, writable. Override the round's display name.
round.event_type   -- string, writable. One of: "Race", "TimeTrial", "Practice", "Freestyle", "Endurance", "CasualPractice", "Game"
round.game_type_name  -- string, writable. Game type identifier.
```

`round.stage_index` is the most reliable way to reason about position within a stage. It counts all rounds in order regardless of event type, so it stays correct even when a stage mixes Race and TimeTrial rounds.

---

## Input: `pilots`

A list of pilot objects for this round.

```lua
pilots[i].id    -- string, unique pilot ID
pilots[i].name  -- string, pilot's display name
```

---

## Input: `channels`

A list of available channel objects for this round.

```lua
channels[i].id               -- string, unique channel ID
channels[i].name             -- string, display name e.g. "R1", "F4"
channels[i].band             -- string, band name e.g. "Raceband", "Fatshark"
channels[i].band_type        -- string, technology group: "Analogue", "DJIDigital", or "HDZeroDigital"
channels[i].channel_group_id -- int, interference group index (1-based). Channels sharing the same
                             --   id cannot be used in the same race (they share a frequency group).
```

---

## Input: `options`

```lua
options.max_pilots_per_race  -- int, maximum pilots per race (number of channels)
options.target_laps   -- int, the event's configured target lap count
options.pb_laps       -- int, the event's configured PB lap count
```

---

## Round Offsets

Many helper functions accept an optional **round offset** argument. Offsets are relative to the round currently being generated:

| Offset | Meaning |
|--------|---------|
| `0`    | Current round (being generated — no races exist yet) |
| `-1`   | Previous round (the default when omitted) |
| `-2`   | Two rounds back |
| `-3`   | Three rounds back |

Rounds are ordered by their insertion order within the event, ignoring event type. This means a stage mixing Race and TimeTrial rounds is counted correctly without ambiguity.

---

## Return Format

Return a table of race objects. Each race can be a flat list of pilot IDs, or a table with optional fields:

```lua
-- Simple flat list
return {
    { pilots[1].id, pilots[2].id, pilots[3].id },
    { pilots[4].id, pilots[5].id, pilots[6].id },
}

-- With bracket and target laps
return {
    { bracket="Losers",  target_laps=3, pilots={ pilots[1].id, pilots[2].id } },
    { bracket="Winners", target_laps=5, pilots={ pilots[3].id, pilots[4].id } },
}
```

Both formats can be mixed freely. Pilots not included in any race are silently ignored. Any pilot of the event can be included, even if they sat out the previous round. Channel assignment is handled automatically by the app, preserving each pilot's previous channel where possible.

### Race object fields

```lua
race.bracket      -- string, optional. "None", "Winners", "Losers", "A", "B", "C" ... (default "None")
race.target_laps  -- int, optional. Override the lap count for this specific race.
race.pilots       -- table of pilot IDs. If omitted, the array part of the race table is used.
```

---

## Helper Functions

### `log(message)`
Writes a message to the UI log (UILog.txt). Useful for debugging.
```lua
log("winners: " .. #winners .. ", losers: " .. #losers)
```

### `ordinal(n)`
Converts a number to an ordinal string.
```lua
ordinal(1)  -- "1st"
ordinal(2)  -- "2nd"
ordinal(11) -- "11th"
```

### `shuffle(list)`
Returns a randomly shuffled copy of a list.
```lua
local shuffled = shuffle(pilots)
```

### `map(list, fn)`
Returns a new table with `fn` applied to each item.
```lua
local positions = map(get_results(pilot.id), function(r) return r.position end)
```

### `filter(list, fn)`
Returns a new table containing only items where `fn(item)` returns true.
```lua
local finished = filter(get_results(pilot.id), function(r) return not r.dnf end)
```

### `sum(list [, fn])`
Returns the sum of `fn(item)` for each item. If no `fn`, sums the items directly.
```lua
local total_points = sum(get_results(pilot.id), function(r) return r.points end)
```

### `average(list [, fn])`
Returns the average of `fn(item)` across all items. Returns `0` if the list is empty.
```lua
local avg_position = average(get_results(pilot.id), function(r) return r.position end)
```

### `min(list [, fn])`
Returns the item with the lowest `fn(item)` value. If no `fn`, compares items directly.
```lua
local best_result = min(get_results(pilot.id), function(r) return r.time end)
```

### `max(list [, fn])`
Returns the item with the highest `fn(item)` value. If no `fn`, compares items directly.
```lua
local worst_result = max(get_results(pilot.id), function(r) return r.position end)
```

### `sort_by(list, fn)`
Returns a sorted copy of a list. `fn(item)` returns the sort key (number or string). Sorts ascending.
```lua
local by_points = sort_by(pilots, function(p) return get_points(p.id) end)
local by_time   = sort_by(pilots, function(p) return get_best_consecutive_laps(p.id, 3) end)
```

### `history(pilot_id_a, pilot_id_b)`
Returns the number of times two pilots have been in the same race across all races.
```lua
local times = history(pilots[1].id, pilots[2].id)
```

### `minimise_channel_change(race)`
Reorders pilots within a single race so the app's channel assignment gives as many pilots as possible their previous channel. Call on each race before returning.
```lua
race1 = minimise_channel_change(race1)
```

---

## Pilot Data Functions

### `get_results(pilot_id [, from_offset [, to_offset]])`
Returns a list of result objects for a pilot, oldest first. Defaults to all results up to the previous round. Use `from_offset` and `to_offset` to narrow the window — both are round offsets and both are optional.

```lua
local results = get_results(pilot.id)           -- all results up to previous round
local recent  = get_results(pilot.id, -3)       -- from 3 rounds ago to previous round
local window  = get_results(pilot.id, -5, -2)   -- specific window
local one     = get_results(pilot.id, -2, -2)   -- exactly 2 rounds ago
```

Each result object has:
```lua
result.points    -- int,    points scored
result.position  -- int,    finish position (1 = first)
result.laps      -- int,    laps completed
result.dnf       -- bool,   true if did not finish
result.round     -- int,    round number this result is from
result.time      -- number, race time in seconds, from the start to the end of the last lap, holeshot included. Time of the best laps in a TimeTrial round. 0 if none
```

### `has_any_results([round_offset])`
Returns `true` if any race in the given round has ended. Defaults to the previous round (`-1`).
```lua
if has_any_results() then
    pilots = pilots_with_results(pilots)
end
if has_any_results(-2) then ... end
```

### `all_results_in([round_offset])`
Returns `true` if all races in the given round have ended. Defaults to the previous round. Useful to hold off generating a new round until the previous one is fully complete.
```lua
if has_any_results() and not all_results_in() then
    return nil  -- not ready yet, leave existing races unchanged
end
if all_results_in(-2) then ... end
```

### `has_result(pilot_id [, round_offset])`
Returns `true` if the pilot has a completed race in the given round. Defaults to the previous round.
```lua
if has_result(pilot.id) then
    -- pilot has actually flown this round
end
if has_result(pilot.id, -2) then ... end
```

### `pilots_with_results(pilots [, round_offset])`
Returns a filtered copy of the pilots list containing only those with a completed race in the given round. Defaults to the previous round.
```lua
pilots = pilots_with_results(pilots)
-- or filter by a specific round
pilots = pilots_with_results(pilots, -2)
```

### `top_half(pilot_id [, round_offset])`
Returns `true` if the pilot finished in the top half of their race in the given round, or if their race has not ended yet. Returns `false` if their race ended and they finished in the bottom half. Defaults to the previous round.
```lua
if top_half(pilot.id) then
    table.insert(a_final, pilot.id)
end
if top_half(pilot.id, -2) then ... end
```

### `is_first_round()`
Returns `true` if this is the first round of the current stage (i.e. there is no previous round in this stage). Equivalent to checking `round.stage_index == 1`.
```lua
if not is_first_round() then
    pilots = pilots_with_results(pilots)
end
```

### `get_pilots_in_event()`
Returns a list of all pilot objects registered in the event.
```lua
local everyone = get_pilots_in_event()
-- everyone[i].id, everyone[i].name
```

### `get_pilots_in_round([round_offset])`
Returns a list of pilot objects who were in any race in the given round. Defaults to the previous round.
```lua
local last_round_pilots = get_pilots_in_round()
local two_back = get_pilots_in_round(-2)
```

### `get_round_info([round_offset])`
Returns a table of information about the given round, or `nil` if the round does not exist. Defaults to the previous round.
```lua
local info = get_round_info()
-- info.number      -- int,    round number within its event type
-- info.event_type  -- string, e.g. "Race", "TimeTrial"
-- info.name        -- string, display name
-- info.stage_index -- int,    1-based position within the stage

local prev_type = get_round_info(-1).event_type
```

### `get_round_by_stage_index(stage_index)`
Returns the round at the given 1-based position within the current stage, or `nil` if the index is out of range. Returns the same info table as `get_round_info`.
```lua
local first = get_round_by_stage_index(1)
if first then
    -- first.number, first.event_type, first.name, first.stage_index
end
```

### `get_unflown_pilots(pilot_id)`
Returns a list of pilot objects this pilot has not yet raced against.
```lua
local fresh = get_unflown_pilots(pilot.id)
-- fresh[i].id, fresh[i].name
```

### `get_bracket(pilot_id [, round_offset])`
Returns the bracket string this pilot was in during the given round. Defaults to the previous round.
Possible values: `"None"`, `"Winners"`, `"Losers"`, `"A"`, `"B"`, `"C"` etc.
```lua
if get_bracket(pilot.id) == "Winners" then ... end
if get_bracket(pilot.id, -2) == "Losers" then ... end
```

---

## Lap Time Functions

All times are returned in **seconds** as a decimal number. Returns `0` if the pilot has no data.

### `get_best_consecutive_laps(pilot_id, lap_count [, from_offset [, to_offset]])`
Best consecutive `lap_count` laps across all races, optionally filtered to a round range. Use `lap_count = 1` for single-lap PB.
```lua
local pb     = get_best_consecutive_laps(pilot.id, 1)           -- all time
local best3  = get_best_consecutive_laps(pilot.id, 3)           -- all time, 3 consecutive laps
local recent = get_best_consecutive_laps(pilot.id, 1, -3)       -- last 3 rounds
local window = get_best_consecutive_laps(pilot.id, 1, -5, -2)   -- specific window
```

### `get_lap_times(pilot_id [, round_offset [, include_holeshot]])`
Returns the list of lap times of a pilot in the given round. Defaults to the previous round, without the holeshot.
```lua
local laps  = get_lap_times(pilot.id)
local total = sum(get_lap_times(pilot.id, -1, true))  -- holeshot included
```

---

## Channel Functions

### `get_channels()`
Returns a list of all channel objects available in the event. Same format as the `channels` input parameter (fields: `id`, `name`, `band`, `band_type`, `channel_group_id`). Useful for grouping pilots by technology type or avoiding interference conflicts in custom assignment logic.
```lua
local all_channels = get_channels()
-- find all analogue channels
local analogue = filter(all_channels, function(ch) return ch.band_type == "Analogue" end)
-- group channels by interference group
-- channels with the same channel_group_id cannot be used in the same race
```

### `get_last_channel(pilot_id [, round_offset])`
Returns the channel object the pilot was on in the given round, or `nil` if they have no channel for that round. Defaults to the previous round.
```lua
local ch = get_last_channel(pilot.id)
if ch then
    print(ch.id, ch.name, ch.band)
end
local ch_prev = get_last_channel(pilot.id, -2)
```

### `get_interfering_channels(channel_id)`
Returns a list of channel objects that interfere with the given channel (same frequency band conflicts).
```lua
local blocked = get_interfering_channels(channels[1].id)
```

### `count_channel_changes(pilot_id)`
Returns how many times this pilot has been assigned a different channel across all races in the event.
```lua
local changes = count_channel_changes(pilot.id)
```

---

## Standings Function

Define `standings(pilots, options)` alongside `generate()` to display a live result card that updates after each race. If omitted, no result card is shown for this stage.

Standings are also automatically saved to the stage and synced to the website along with the rest of the event data.

```lua
function standings(pilots, options)
    return {
        headings = { "R1", "R2", "Score" },  -- optional column headers
        rows = {
            { pilot_id = pilots[1].id, name = "Alice", values = { "10", "8", "18" } },
            { pilot_id = pilots[2].id, name = "Bob",   values = {  "8", "9", "17" } },
        }
    }
end
```

### Parameters

- **`pilots`** — list of pilot objects who have raced in this stage so far. Same format as in `generate()`: `pilots[i].id`, `pilots[i].name`.
- **`options`** — `options.target_laps`, `options.pb_laps`. (No `race_count` or `max_pilots_per_race` — those are generation-only.)

### Return value

A table with:

| Field | Type | Description |
|-------|------|-------------|
| `headings` | table of strings, optional | Column header labels. Omit to show no header row. |
| `rows` | table of row objects | Ordered list of result rows — first entry is rank 1. |

Each row object:

| Field | Type | Description |
|-------|------|-------------|
| `name` | string | Pilot display name. |
| `pilot_id` | string, optional | The pilot's `id`. Omit for rows that don't represent a specific pilot. |
| `values` | table of strings | One string per column. The **last value** is the counting score (shown bold). |

Returning `nil` suppresses the display until data is ready.

### Helper functions in `standings()`

All the same helper functions available in `generate()` work here too — `get_results()`, `get_best_consecutive_laps()`, `get_bracket()`, etc. Round offsets are relative to the last round in the stage, so `get_results(pilot.id)` returns all results up to and including the most recent round.

---

## Examples

### Random Draw

Randomly shuffles pilots across heats each round.

```lua
name = "Random Draw"
description = "Randomly distributes pilots across heats"

function generate(round, pilots, channels, options)
    local shuffled = shuffle(pilots)
    local heats = {}

    for i = 1, options.race_count do
        heats[i] = {}
    end

    for i, pilot in ipairs(shuffled) do
        local heat_index = ((i - 1) % options.race_count) + 1
        table.insert(heats[heat_index], pilot.id)
    end

    return heats
end
```

---

### Points Grouped

Sorts pilots by cumulative points so lower scorers race together and top scorers race together. Includes a standings card showing total points.

```lua
name = "Points Grouped"
description = "Pilots sorted by points. Lowest scorers race together, highest scorers race together."

function generate(round, pilots, channels, options)
    local max = options.max_pilots_per_race

    local sorted = sort_by(pilots, function(p)
        return sum(get_results(p.id), function(r) return r.points end)
    end)

    local races = {}
    for i = 1, #sorted, max do
        local race_pilots = {}
        for j = i, math.min(i + max - 1, #sorted) do
            table.insert(race_pilots, sorted[j].id)
        end
        table.insert(races, minimise_channel_change(race_pilots))
    end

    return races
end

function standings(pilots, options)
    local scored = {}
    for _, p in ipairs(pilots) do
        local total = sum(get_results(p.id), function(r) return r.points end)
        table.insert(scored, { id = p.id, name = p.name, points = total })
    end

    scored = sort_by(scored, function(p) return -p.points end)

    local rows = {}
    for _, p in ipairs(scored) do
        table.insert(rows, { pilot_id = p.id, name = p.name, values = { tostring(p.points) } })
    end

    return { headings = { "Points" }, rows = rows }
end
```

---

### Double Elimination

Winners bracket and Losers bracket. Lose twice and you're out. When fewer active pilots remain than fit in one race, they collapse into a single final. Includes a standings card showing current bracket or final position for eliminated pilots.

See `double_elimination.lua` for the full implementation.

---

### Triple Elimination (Pro Spec)

MultiGP Pro Spec for 6 to 16 pilots: three matches scored on points, then a Chase the Ace grand final. Add it from the qualifying results card.

| Round | Races | Pilots |
|-------|-------|--------|
| 1, 3, 5 | Heats of a match | Everyone, snake seeded from qualifying, then from the previous match |
| 2, 4, 6 | Match final | Each heat winner as soon as their heat is finished, then the best other pilots on laps and time |
| 7, if needed | Race off | Pilots tied on points for the last grand final seats |
| Next rounds | Grand final | Match winners, then the best points totals. First to two wins |

The number of heats follows the number of channels in the event, with at least two heats. The number of seats in the finals and the points are constants at the top of the script. To keep a variant, copy the file and change its `name`.

If pilots tie for the last seats in the race off itself, the script waits until it is flown again.

The standings show the points and the heat time of each match. The time runs from the start of the race, and starts with the number of laps for pilots who did not finish: `2L 45.50`. Pilots who miss the match final get their points once every heat is finished, `-` means not known yet. Finalists waiting for their final are ranked on the fewest points they can get from it. The first pilot to two wins takes the grand final. The others are ranked on `Final`, the sum of their places in its races: the lowest is best, and the latest race breaks ties.

See `pro_spec.lua` for the full implementation.

---

### Ladder

Groups by level for as many rounds as you want. Race 1 is the strongest group, seeded from qualifying. After each round, the last pilot of a group swaps with the first of the group below. Add it from the qualifying results card.

If several pilots of a group do not start, the worst ranked before the round goes down. Qualifying decides in the first round.

The next round fills up as groups finish. Remove the round that has been prepared to end the stage: the standings are valid after any round. To resume it, use **Add Round → Continue Ladder**.

A pilot scores their place in the round: the number of pilots in the groups above, plus their position in the race. The lowest total wins, then the best round, then the latest round. Only rounds that everyone has finished count in the total.

To add a final, remove the prepared round, then add **Chase the Ace** from the standings card of the ladder. It takes as many pilots as there are channels. Set `SEATS` at the top of `chase_the_ace.lua` to take fewer.

See `ladder.lua` for the full implementation.
