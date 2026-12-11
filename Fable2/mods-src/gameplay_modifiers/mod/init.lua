-- Gameplay Modifiers (AAA-40): each hero's own scales for damage dealt, damage taken, experience
-- earned and gold found, set on a page of the pause menu.
--
-- Opt-in twice over: the mod ships switched off like every bundled mod, and with it on every scale
-- starts at 100%, the game as it is. A scale is stored per hero (Refii.player_save, so it goes home
-- with the hero's save: player one's main save, a local player two's own, an online joiner's own)
-- and a New Game starts at 100% again.
--
--   hit        — a hit's damage before the game's own arithmetic (as souls_combat scales it): a hero's
--                hit on anyone else by its DEALT scale, a hit on a hero by anyone else by its TAKEN scale.
--                Hero on hero is left alone. The world decides hits, so online the host applies both
--                heroes' scales.
--   experience — earned experience (not a spend, not a refund, not the co-op share) by the hero's XP scale.
--   gold       — gold coming in (not spending, not the co-op split) by the hero's GOLD scale.
--
-- The page's rows are stated here (set_menu_rows) for the player whose menu it is; each steps its
-- scale through STEPS and wraps.

GameplayModifiers = GameplayModifiers or {}
local M = GameplayModifiers

local STEPS = { 25, 50, 75, 100, 125, 150, 200, 300 }

-- The scales, in the page's order: the store key and the row's label tag.
local SCALES = {
	{ id = "dealt", key = "modifiers.damage_dealt", tag = "GAMEPLAY_MODIFIERS_DAMAGE_DEALT" },
	{ id = "taken", key = "modifiers.damage_taken", tag = "GAMEPLAY_MODIFIERS_DAMAGE_TAKEN" },
	{ id = "xp", key = "modifiers.experience", tag = "GAMEPLAY_MODIFIERS_EXPERIENCE" },
	{ id = "gold", key = "modifiers.gold", tag = "GAMEPLAY_MODIFIERS_GOLD" },
}

local BY_ID = {}
for _, scale in ipairs(SCALES) do
	BY_ID[scale.id] = scale
end

local function IsPlayer(p)
	return p == 1 or p == 2
end

-- A hero's scale in percent; 100 when unset, or when the store holds something not on STEPS.
local function Percent(p, scale)
	local value = Refii.player_value(p, scale.key, 100)
	for _, step in ipairs(STEPS) do
		if value == step then
			return step
		end
	end
	return 100
end

local function Factor(p, scale)
	return Percent(p, scale) / 100
end

local function Rows(p)
	local rows = {}
	for _, scale in ipairs(SCALES) do
		rows[#rows + 1] = {
			name = scale.id,
			label = "{" .. scale.tag .. "}: " .. Percent(p, scale) .. "%",
			command = "Mod:lua:GameplayModifiers.step:" .. scale.id,
		}
	end
	rows[#rows + 1] = { name = "reset", label = "{GAMEPLAY_MODIFIERS_RESET}", command = "Mod:lua:GameplayModifiers.reset" }
	Refii.set_menu_rows("gameplay_modifiers.root", rows, p)
end

-- arg the scale's id: the next step, wrapping to the first.
function M.step(arg, e)
	local p = e and e.player or 1
	local scale = BY_ID[arg or ""]
	if scale == nil or not IsPlayer(p) then
		return
	end
	local now = Percent(p, scale)
	local next = STEPS[1]
	for i, step in ipairs(STEPS) do
		if step == now then
			next = STEPS[(i % #STEPS) + 1]
		end
	end
	Refii.player_save(p, scale.key, next)
	Rows(p)
end

-- Every scale back to 100%.
function M.reset(_, e)
	local p = e and e.player or 1
	if not IsPlayer(p) then
		return
	end
	for _, scale in ipairs(SCALES) do
		Refii.player_save(p, scale.key, 100)
	end
	Rows(p)
end

Refii.on("hit", function(e)
	if not (e.damage > 0) then
		return
	end
	local victim_hero, attacker_hero = IsPlayer(e.victim_player), IsPlayer(e.attacker_player)
	if attacker_hero and not victim_hero then
		e.damage = e.damage * Factor(e.attacker_player, BY_ID.dealt)
	elseif victim_hero and not attacker_hero then
		e.damage = e.damage * Factor(e.victim_player, BY_ID.taken)
	end
end)

Refii.on("experience", function(e)
	if IsPlayer(e.player) and not e.spend and not e.nested and e.amount > 0 then
		e.amount = e.amount * Factor(e.player, BY_ID.xp)
	end
end)

Refii.on("gold", function(e)
	if IsPlayer(e.player) and not e.share and e.delta > 0 then
		local factor = Factor(e.player, BY_ID.gold)
		if factor ~= 1 then
			e.delta = math.floor(e.delta * factor + 0.5)
		end
	end
end)

Refii.on("mod_menu_row", function(e)
	if e.menu == "pause-root" and e.row == "gameplay_modifiers.menu" then
		Rows(e.player)
	end
end)

Refii.on("hero_ready", function(e)
	Rows(e.player)
end)
