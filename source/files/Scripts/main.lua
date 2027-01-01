-- WeaponBench for State of Decay 2 (38.2) -- v2.2.9
-- Alt+F opens the external overlay (WeaponBenchOverlay.exe); this Lua backend performs all game edits.
-- Muzzle: pulled from the community supply locker, one unit deducted on success.
-- Scope / magazine: changed with RangedWeaponItemInstance:AddMod; restoring a
-- category to the blueprint default may instead use RemoveMod when the weapon
-- has no default mod in that category. Each changed category costs 10 Parts.
-- Fire mode: the modification option was removed in v2.2.2. The native mode is
-- only displayed read-only; this backend never writes FireMode/CDO/FireModeIndex.
-- Skin: dynamic material instance per weapon component with a runtime Diffuse
-- override, or restore the base material; each costs 1 Chemical.
-- Confirm is transactional: scope, magazine and skin are applied together, then resources are settled.

local folder = debug.getinfo(1, "S").source:match("^@(.+[/\\])")
local root = folder:gsub("Scripts[\\/]$", "")
local statePath = root .. "ui_state.txt"
local cmdPath = root .. "ui_cmd.txt"
local viewPath = root .. "ui_view.txt"
local exePath = root .. "WeaponBenchOverlay.exe"
local skinStorePath = root .. "ui_skins.txt"
local legacySkinItemsPath = root .. "ui_skin_items.txt"
local skinItemsPrefix = root .. "ui_skin_items_"
local legacyClaimPath = root .. "ui_claim_legacy_skins.txt"
local legacyFireStorePath = root .. "ui_firemodes.txt"
local VERSION = "2.2.9"

local function log(...)
    local parts = {}
    for i = 1, select("#", ...) do parts[#parts + 1] = tostring(select(i, ...)) end
    print("[WeaponBench] " .. table.concat(parts, " ") .. "\n")
end

local function validObj(v)
    if type(v) ~= "userdata" then return false end
    local ok, res = pcall(function() return v:IsValid() end)
    return ok and res == true
end

local function normalize(v)
    if type(v) ~= "userdata" then return v end
    for _ = 1, 5 do
        if validObj(v) then return v end
        local ok, inner = pcall(function() return v:get() end)
        if ok and inner ~= nil and inner ~= v then v = inner else break end
    end
    return v
end

local function fnameOf(v)
    local ok, n = pcall(function() return v:GetFName():ToString() end)
    if ok then return n end
    return nil
end

local function fnameStr(v)
    local ok, s = pcall(function() return v:ToString() end)
    if ok and type(s) == "string" then return s end
    return tostring(v)
end

local function strOf(v)
    v = normalize(v)
    if type(v) == "string" then return v end
    if type(v) == "number" or type(v) == "boolean" then return tostring(v) end
    if type(v) == "userdata" then
        local ok, s = pcall(function() return v:ToString() end)
        if ok and type(s) == "string" then return s end
    end
    return tostring(v)
end

local function fullNameOf(v)
    v = normalize(v)
    if not validObj(v) then return nil end
    local ok, s = pcall(function() return v:GetFullName() end)
    if ok then return s end
    return nil
end

local function arrayLen(arr)
    if not arr then return 0 end
    local ok, n = pcall(function() return arr:GetArrayNum() end)
    if ok and type(n) == "number" then return n end
    local ok2, n2 = pcall(function() return #arr end)
    if ok2 and type(n2) == "number" then return n2 end
    local count = 0
    pcall(function() for _ in pairs(arr) do count = count + 1 end end)
    return count
end

local function sortedKeys(t)
    local keys = {}
    for k in pairs(t) do keys[#keys + 1] = k end
    table.sort(keys)
    return keys
end

local function loadMap(path)
    local out = {}
    local f = io.open(path, "r")
    if not f then return out end
    for line in f:lines() do
        local k, v = line:match("^([^\t\r\n]+)\t([^\t\r\n]+)")
        if k and v then out[k] = v end
    end
    f:close()
    return out
end

local function saveMap(path, map)
    local lines = {}
    for _, k in ipairs(sortedKeys(map)) do lines[#lines + 1] = k .. "\t" .. tostring(map[k]) end
    local ok, err = pcall(function()
        local f = assert(io.open(path, "w"))
        f:write(table.concat(lines, "\n") .. (#lines > 0 and "\n" or ""))
        f:close()
    end)
    if not ok then log("store write failed", path, tostring(err)) end
end

-- Skin textures. Grass keeps the game's approved native texture. Forest,
-- desert, sand, snow and blue are provided by the companion
-- 004-WeaponBenchSkins_P.pak, which overrides existing diffuse texture slots so
-- the game loads them on its normal asset path (the game has no runtime asset
-- registry, so LoadAsset cannot load new loose packages).
local SKIN_ORDER = { "grass", "blue", "forest", "desert", "sand", "snow" }
-- Persisted skins are replayed shortly after the save reports READY.  The
-- previous fixed 8-second delay made a stored snow skin appear ~10 seconds
-- after loading.  Wait only for the weapon component itself, then for the
-- requested texture; use the emergency fallback after five seconds.
local SKIN_REPLAY_DELAY = 2.0
local SKIN_FALLBACK_DELAY = 5.0
-- Per-item bindings are resolved after the player's carried inventory has
-- appeared, and re-adopted by recorded location while the save is still
-- settling (the game may recreate transient item objects after READY).
local SKIN_INIT_DELAY = 1.5
local SKIN_SETTLE_WINDOW = 6.0
-- v2.2.9 keeps the game thread responsive.  Full inventory/locker position
-- bookkeeping used to run every 0.5s and unresolved records rescanned every
-- item for each record; that produced 70-80ms game-thread spikes.  Tracking
-- is now slower, indexed, and state publishing is throttled (but notice
-- changes are written immediately).
local SKIN_TRACK_INTERVAL = 1.0
local SKIN_LOCKER_INTERVAL = 2.0
local STATE_PUBLISH_INTERVAL = 0.25
local SKINS = {
    grass  = { label = "草地迷彩", en = "Grass Camo",    path = "/Game/Art/Characters/Textures/Patterns/camo_02_p" },
    blue   = { label = "蓝色迷彩", en = "Blue Camo",     path = "/Game/Art/Characters/Textures/Patterns/camo_04_a" },
    forest = { label = "森林迷彩", en = "Forest Camo",   path = "/Game/Art/Characters/Textures/Patterns/camo_03_p" },
    desert = { label = "沙漠迷彩", en = "Desert Camo",   path = "/Game/Art/Characters/Textures/Patterns/camo_01_p" },
    sand   = { label = "沙色", en = "Sand",     path = "/Game/Art/Characters/Textures/Patterns/camo_06_a" },
    snow   = { label = "雪地迷彩", en = "Snow Camo",     path = "/Game/Art/Weapons/Rifle_Arctic_Warfare/rifle_arctic_warfare_a", fallback = "/Game/Art/Environment/Shared_Materials/Paint_Vinyl_White_01/paint_vinyl_white_01_a" },
}

local S = {
    ready = false,
    pc = nil, pawn = nil, eq = nil, locker = nil,
    longarm = nil, sidearm = nil,
    catalog = nil,
    noticeId = 0, noticeCode = "NONE", noticeDetail = "-",
    started = os.time(),
    textures = {},
    defaultMods = {},
    skinStore = {},
    skinRecords = {},
    skinBindings = {},
    skinBindingsLoaded = false,
    skinBindingsDirty = false,
    stateDirty = false,
    overlayVisible = false,
    lastPublish = 0,
    lastStateText = nil,
    communityKey = nil,
    communityName = "",
    communityStoreFile = nil,
    lastSkinTrack = 0,
    lastLockerTrack = 0,
    lastSkinInitTry = 0,
    skinMids = {},
    skinMidBase = {},
    lastReapply = 0,
}
-- UE4SS 4.0+ deprecates LoopAsync and its async thread is not safe for
-- component/material calls. Use the game-thread loop when available.
local GAME_THREAD_LOOP = (type(LoopInGameThreadWithDelay) == "function")

local function notice(code, detail)
    S.noticeId = S.noticeId + 1
    S.noticeCode = tostring(code or "ERR_UNKNOWN")
    S.noticeDetail = tostring(detail or "-"):gsub("[\t\r\n]", " ")
    S.stateDirty = true
end

local function overlayVisibleNow()
    local f = io.open(viewPath, "r")
    if not f then return true end
    local s = f:read(1)
    f:close()
    return s == "1"
end

local function launchOverlay(quiet)
    local f = io.open(exePath, "rb")
    if not f then log("overlay exe missing:", exePath); return end
    f:close()
    local cmd = 'start "" /B "' .. exePath .. '" "' .. statePath .. '" "' .. cmdPath .. '" > nul 2>&1'
    local ok, err = pcall(function() os.execute(cmd) end)
    if not quiet or not ok then log("overlay launch", ok and "ok" or "failed", tostring(err or "")) end
end

local function acquirePlayer()
    local ok, pcs = pcall(function() return FindAllOf("VanillaPlayerController_BP_C") end)
    if not ok or type(pcs) ~= "table" then return nil end
    for _, p in ipairs(pcs) do
        local good = false
        pcall(function() good = validObj(p) and validObj(p.Pawn) end)
        if good then return p, p.Pawn end
    end
end

local function acquireLocker(pc)
    local ok, list = pcall(function() return FindAllOf("StorageInventory") end)
    if not ok or type(list) ~= "table" then return nil end
    local best, bestSize = nil, -1
    for _, inv in ipairs(list) do
        local good, full = pcall(function() return validObj(inv) and inv:GetFullName() or "" end)
        if good and full and full:find("VanillaPlayerController_BP_C_0.CommunityComponentBp.StorageInventory_", 1, true) then
            if full:find("CommunityComponentBp.StorageInventory_0", 1, true) then return inv end
            local size = -1
            pcall(function() size = inv:GetSize() end)
            if size > bestSize then best, bestSize = inv, size end
        end
    end
    return best
end

local function buildCatalog()
    local map, scopes, mags, byLower = {}, {}, {}, {}
    local ok, classes = pcall(function() return FindObjects(0, "Class", nil, 0, 0, false) end)
    if not ok or type(classes) ~= "table" then return nil end
    for _, c in ipairs(classes) do
        local full = ""
        pcall(function() full = c:GetFullName() end)
        if full:find("^BlueprintGeneratedClass /Game/Items/Mods/") then
            local isMod = false
            pcall(function()
                local cur, guard = c, 0
                while cur and guard < 30 do
                    guard = guard + 1
                    local okv, v = pcall(function() return cur:IsValid() end)
                    if not okv or not v then break end
                    if fnameOf(cur) == "RangedWeaponModItem" then isMod = true; break end
                    local okS, nxt = pcall(function() return cur:GetSuperStruct() end)
                    if not okS then break end
                    cur = nxt
                end
            end)
            if isMod then
                local okc, cdo = pcall(function() return c:GetCDO() end)
                if okc and cdo then
                    local name = fnameOf(c)
                    if name and not name:lower():find("^test") then
                        local atype, mtype = 0, 0
                        pcall(function() atype = tonumber(normalize(cdo.AttachmentType)) or 0 end)
                        pcall(function() mtype = tonumber(normalize(cdo.ModType)) or 0 end)
                        if atype == 0 then
                            local okG, g = pcall(function() return normalize(cdo:GetAttachmentType()) end)
                            if okG then atype = tonumber(g) or 0 end
                        end
                        if atype == 1 or atype == 2 or atype == 3 then
                            map[name] = { cls = c, kind = atype, modtype = mtype, name = name }
                            byLower[name:lower()] = map[name]
                            if atype == 3 then scopes[#scopes + 1] = name elseif atype == 1 then mags[#mags + 1] = name end
                        end
                    end
                end
            end
        end
    end
    table.sort(scopes)
    table.sort(mags)
    log("catalog built", #scopes, "sights", #mags, "magazines")
    return { map = map, scopes = scopes, mags = mags, byLower = byLower }
end

local function itemClassOf(item)
    local ok, cls = pcall(function() return normalize(item:GetItemClass()) end)
    if ok and validObj(cls) then return cls, fnameOf(cls) end
end

local function lockerItems()
    local items = {}
    if not validObj(S.locker) then return items end
    local ok, raw = pcall(function() return S.locker:GetItemsCopy() end)
    if not ok or type(raw) ~= "table" then return items end
    local n = arrayLen(raw)
    for i = 1, n do
        local okI, v = pcall(function() return raw[i] end)
        if not okI then v = nil end
        local item = normalize(v)
        if validObj(item) then
            local cls, name = itemClassOf(item)
            if name then
                local cnt = 0
                pcall(function() cnt = tonumber(item:GetCount()) or 0 end)
                items[#items + 1] = { obj = item, cls = cls, name = name, count = cnt, index = i }
            end
        end
    end
    return items
end

local function scanLocker()
    local parts, chemicals = 0, 0
    local stock, order = {}, {}
    for _, it in ipairs(lockerItems()) do
        if it.count > 0 then
            if it.name == "MiscItemParts_C" then
                parts = parts + it.count
            elseif it.name == "MiscItemReagents_C" then
                chemicals = chemicals + it.count
            elseif S.catalog and S.catalog.map[it.name] and S.catalog.map[it.name].kind == 2 then
                if not stock[it.name] then stock[it.name] = { count = 0, cls = it.cls }; order[#order + 1] = it.name end
                stock[it.name].count = stock[it.name].count + it.count
            end
        end
    end
    table.sort(order)
    return parts, order, stock, chemicals
end

local function modsOf(w)
    local names, set = {}, {}
    local ok, list = pcall(function() return w:GetMods() end)
    if ok and type(list) == "table" then
        for _, raw in pairs(list) do
            local m = normalize(raw)
            if validObj(m) then
                local n = fnameOf(m)
                if n then names[#names + 1] = n; set[n] = true end
            end
        end
    end
    table.sort(names)
    return names, set
end

local function getWeapon(tab)
    if not validObj(S.eq) then return nil end
    local slot = (tab == 0) and 1 or 5
    local ok, raw = pcall(function() return S.eq:GetSlot(slot) end)
    if not ok then return nil end
    local w = normalize(raw)
    if not validObj(w) then return nil end
    local okc, clsName = pcall(function() return fnameOf(w:GetClass()) end)
    if not okc or not clsName or not clsName:find("RangedWeaponItemInstance", 1, true) then return nil end
    return w
end

local function weaponClassName(w)
    local name = nil
    pcall(function()
        local cls = normalize(w:GetRangedWeaponItemClass())
        if validObj(cls) then name = fnameOf(cls) end
    end)
    return name or "?"
end

-- =====================================================================
-- Fire mode helpers
-- =====================================================================
-- Read-only: the native row is shown in the weapon summary. There are no
-- write helpers in this file any more.
local function parseFireRow(row)
    row = tostring(row or "")
    local mask, burst = 0, 1
    local function b(n) return tonumber(n) or 1 end
    if row == "Default" then mask = 1
    elseif row == "SemiAutoAndFullAuto" then mask = 5
    elseif row == "SemiAutoAndBurst2" then mask = 3; burst = 2
    elseif row == "SemiAutoAndBurst3" then mask = 3; burst = 3
    elseif row == "SemiAutoAndBurst3AndFullAuto" then mask = 7; burst = 3
    elseif row == "FullAutoOnly" or row == "AUTOMATIC" or row == "FullAuto" then mask = 4
    elseif row == "JustBurst3" then mask = 2; burst = 3
    elseif row == "None" or row == "" then mask = 0
    else
        local n = row:match("^Burst(%d+)")
        if n then mask = 2; burst = b(n)
        else
            local low = row:lower()
            local hasSemi = low:find("semi", 1, true) ~= nil
            local hasAuto = low:find("automatic", 1, true) ~= nil or low:find("fullauto", 1, true) ~= nil
            local bn = low:match("burst(%d+)") or low:match("justburst(%d+)")
            if hasSemi or bn then
                if hasSemi then mask = mask + 1 end
                if bn then mask = mask + 2; burst = b(bn) end
                if hasAuto then mask = mask + 4 end
            elseif hasAuto then mask = 4 end
        end
    end
    return mask, burst
end

local function modesForMask(mask, burst)
    local modes = {}
    if mask % 2 == 1 then modes[#modes + 1] = { code = "semi", kind = "semi", enum = 2 } end
    if mask % 4 >= 2 then modes[#modes + 1] = { code = "burst3", kind = "burst", enum = 3, burst = burst } end
    if mask >= 4 then modes[#modes + 1] = { code = "auto", kind = "auto", enum = 1 } end
    return modes
end

local function fireInfo(rw)
    local info = { row = "None", mask = 0, burst = 1, modes = {}, index = 0, code = "-" }
    if not validObj(rw) then return info end
    pcall(function()
        local st = normalize(rw:GetStats())
        if validObj(st) then
            local row = strOf(st:GetFireMode())
            info.row = row
            local mask, burst = parseFireRow(row)
            info.mask, info.burst = mask, burst
            info.modes = modesForMask(mask, burst)
            local idx = tonumber(normalize(rw.FireModeIndex)) or 0
            if idx < 0 or idx >= #info.modes then idx = 0 end
            info.index = idx
            if info.modes[idx + 1] then info.code = info.modes[idx + 1].code end
        end
    end)
    return info
end

-- =====================================================================
-- Skin helpers
-- =====================================================================
local function findTexture(path)
    local cached = S.textures[path]
    if validObj(cached) then return cached end
    local ok, list = pcall(function() return FindAllOf("Texture2D") end)
    if not ok or type(list) ~= "table" then return nil end
    for _, t in pairs(list) do
        if validObj(t) then
            local n = fullNameOf(t)
            if n and n:find(path, 1, true) then
                S.textures[path] = t
                return t
            end
        end
    end
    return nil
end

local function weaponComponent(tab)
    if tab == 0 then return S.longarm end
    return S.sidearm
end

local SIGHT_KEYWORDS = {
    "sight", "sights", "scope", "optic", "lens", "glass",
    "reflex", "holo", "reddot", "red_dot", "reticle",
}

local function isSightMaterial(name)
    if not name then return false end
    local low = tostring(name):lower()
    for _, kw in ipairs(SIGHT_KEYWORDS) do
        if low:find(kw, 1, true) then return true end
    end
    return false
end

local function diffuseEntry(mat)
    local arr = nil
    pcall(function() arr = mat.TextureParameterValues end)
    if not arr then return nil end
    local n = arrayLen(arr)
    for i = 1, n do
        local e = normalize(arr[i])
        if validObj(e) then
            local pn = nil
            pcall(function() pn = e.ParameterName end)
            if pn and fnameStr(pn) == "Diffuse" then return e, arr, i end
        end
    end
    return nil
end

-- Enumerate every material slot of the equipped weapon mesh.  A slot is
-- paintable only when it exposes a Diffuse parameter and is not a sight or
-- other optic.  The MCX-RT is the motivating case: slot 0 is
-- m_Assault_MCX_sights_01_inst (iron sight) and slot 1 is
-- m_Assault_MCX_01_inst (the rifle body).
local function weaponMaterialSlots(comp)
    local out = {}
    if not validObj(comp) then return out end
    local sm = nil
    pcall(function() sm = normalize(comp.SkeletalMesh) end)
    if not validObj(sm) then return out end
    local mats = nil
    pcall(function() mats = sm.Materials end)
    if not mats then return out end
    for i = 1, arrayLen(mats) do
        local e = nil
        local okE, raw = pcall(function() return mats[i] end)
        if okE then e = normalize(raw) end
        local base = nil
        if validObj(e) then pcall(function() base = normalize(e.MaterialInterface) end) end
        if validObj(base) then
            local de = diffuseEntry(base)
            local fname, texName = nil, nil
            if de then
                pcall(function() fname = de.ParameterName end)
                pcall(function()
                    local t = normalize(de.ParameterValue)
                    texName = fullNameOf(t)
                end)
            end
            local baseName = fullNameOf(base) or ""
            local sight = isSightMaterial(baseName) or isSightMaterial(texName)
            out[#out + 1] = {
                index = i - 1,
                base = base,
                baseName = baseName,
                fname = fname,
                sight = sight,
                paintable = (fname ~= nil) and not sight,
            }
        end
    end
    return out
end

-- The body slot is the first non-sight material slot that exposes a Diffuse
-- parameter.  MCX-RT: slot 0 is the sight, so slot 1 is chosen.  M416 and
-- X36C keep their original slot 0; their barrel/secondary material slots are
-- deliberately left untouched.  If every diffuse-capable slot is named like
-- a sight/optic, fall back to the first one so the weapon can still be
-- painted.
local function weaponBodySlots(comp)
    local firstNonSight, firstAny = nil, nil
    for _, slot in ipairs(weaponMaterialSlots(comp)) do
        if slot.fname ~= nil then
            if not firstAny then firstAny = slot end
            if not slot.sight then
                firstNonSight = slot
                break
            end
        end
    end
    if firstNonSight then return { firstNonSight } end
    if firstAny then return { firstAny } end
    return {}
end

local function skinTargetPath(skinId)
    if skinId == "default" or not skinId then return nil end
    local def = SKINS[skinId]
    if not def then return nil end
    return def.path
end

local function findSkinTexture(skinId)
    local def = SKINS[skinId]
    if not def then return nil end
    if def.path then
        local tex = findTexture(def.path)
        if validObj(tex) then return tex end
    end
    if def.fallback then
        local tex = findTexture(def.fallback)
        if validObj(tex) then return tex end
    end
    return nil
end

local function targetSkinReady(skinId)
    local def = SKINS[skinId]
    if not def or not def.path then return false end
    return validObj(findTexture(def.path))
end

local function componentKey(comp)
    return fullNameOf(comp) or "?"
end

local function slotKey(comp, index)
    return componentKey(comp) .. "#" .. tostring(index)
end

local function currentSlotMaterial(comp, index)
    local cur = nil
    pcall(function() cur = normalize(comp:GetMaterial(index)) end)
    return cur
end

local function clearSlotCache(comp, index)
    local key = slotKey(comp, index)
    S.skinMids[key] = nil
    S.skinMidBase[key] = nil
end

local function activeSkinMidOnSlot(comp, index)
    local key = slotKey(comp, index)
    local mid = S.skinMids[key]
    if not validObj(mid) then
        S.skinMids[key] = nil
        S.skinMidBase[key] = nil
        return nil
    end
    local cur = currentSlotMaterial(comp, index)
    if validObj(cur) and fullNameOf(cur) == fullNameOf(mid) then return mid end
    return nil
end

local function hasActiveSkinMid(comp)
    if not validObj(comp) then return false end
    for _, slot in ipairs(weaponMaterialSlots(comp)) do
        if activeSkinMidOnSlot(comp, slot.index) then return true end
    end
    return false
end

local function restoreSlot(comp, index, base)
    local okSet, errSet = pcall(function() comp:SetMaterial(index, base) end)
    if not okSet then return false, "restore_failed:" .. tostring(errSet) end
    clearSlotCache(comp, index)
    local now = currentSlotMaterial(comp, index)
    if not validObj(now) or fullNameOf(now) ~= fullNameOf(base) then return false, "restore_verify_failed" end
    return true
end

local function pruneSlotCache(comp, slots)
    local ck = componentKey(comp)
    local prefix = ck .. "#"
    local present = {}
    for _, slot in ipairs(slots) do present[slot.index] = true end
    for key in pairs(S.skinMids) do
        if key:sub(1, #prefix) == prefix then
            local idx = tonumber(key:sub(#prefix + 1))
            if idx and not present[idx] then
                S.skinMids[key] = nil
                S.skinMidBase[key] = nil
            end
        end
    end
    for key in pairs(S.skinMidBase) do
        if key:sub(1, #prefix) == prefix then
            local idx = tonumber(key:sub(#prefix + 1))
            if idx and not present[idx] then S.skinMidBase[key] = nil end
        end
    end
end

local function restoreOurMids(comp, slots)
    for _, slot in ipairs(slots) do
        if activeSkinMidOnSlot(comp, slot.index) then
            local ok, reason = restoreSlot(comp, slot.index, slot.base)
            if not ok then return false, reason end
        end
    end
    return true
end

-- Returns true when every body slot already carries the requested skin and
-- no sight/optic slot carries one of our dynamic materials.
local function isSkinApplied(comp, skinId)
    if not validObj(comp) then return false end
    local slots = weaponMaterialSlots(comp)
    local body = weaponBodySlots(comp)
    if skinId == "default" or not skinId then
        return not hasActiveSkinMid(comp)
    end
    if #body == 0 then return false end
    local target = findSkinTexture(skinId)
    if not validObj(target) then return false end
    local targetName = fullNameOf(target)
    local bodySet = {}
    for _, slot in ipairs(body) do
        bodySet[slot.index] = true
        local key = slotKey(comp, slot.index)
        local mid = S.skinMids[key]
        if not validObj(mid) then return false end
        if S.skinMidBase[key] ~= slot.baseName then return false end
        local cur = currentSlotMaterial(comp, slot.index)
        if not validObj(cur) or fullNameOf(cur) ~= fullNameOf(mid) then return false end
        local tex = nil
        pcall(function() tex = normalize(mid:K2_GetTextureParameterValue(slot.fname)) end)
        if not validObj(tex) or fullNameOf(tex) ~= targetName then return false end
    end
    for _, slot in ipairs(slots) do
        if not bodySet[slot.index] and activeSkinMidOnSlot(comp, slot.index) then return false end
    end
    return true
end

-- Runtime skin update.  The weapon material is a MaterialInstanceConstant
-- (ULAssignMaterialInfo); editing its TextureParameterValues directly does
-- not rebuild the render proxy and is not visible in game.  For each body
-- slot we create a MaterialInstanceDynamic from that slot's base material and
-- set the Diffuse parameter through the native setter.  The parameter name
-- MUST be passed as the existing FName object, not a Lua string (a string
-- crashed the game).  Sight/optic slots are deliberately left untouched.
local function applySkinToComponent(comp, skinId)
    if not validObj(comp) then return false, "no_component" end
    local slots = weaponMaterialSlots(comp)
    if #slots == 0 then return false, "no_material" end
    local body = weaponBodySlots(comp)
    local bodySet = {}
    for _, slot in ipairs(body) do bodySet[slot.index] = true end
    pruneSlotCache(comp, slots)
    -- Never keep one of our dynamic materials on a sight/optic slot.
    for _, slot in ipairs(slots) do
        if not bodySet[slot.index] and activeSkinMidOnSlot(comp, slot.index) then
            local okR, reason = restoreSlot(comp, slot.index, slot.base)
            if not okR then return false, reason end
        end
    end
    local targetPath = skinTargetPath(skinId)
    if targetPath == nil then
        local ok, reason = restoreOurMids(comp, slots)
        if not ok then return false, reason end
        return true, "system"
    end
    if #body == 0 then return false, "no_body_slot" end
    local targetTex = findSkinTexture(skinId)
    if not validObj(targetTex) then return false, "no_texture" end
    for _, slot in ipairs(body) do
        if slot.fname == nil then return false, "no_parameter_name" end
        local key = slotKey(comp, slot.index)
        local mid = S.skinMids[key]
        local cur = currentSlotMaterial(comp, slot.index)
        if not (validObj(mid) and validObj(cur) and fullNameOf(cur) == fullNameOf(mid) and S.skinMidBase[key] == slot.baseName) then
            local okNew, created = pcall(function() return comp:CreateAndSetMaterialInstanceDynamicFromMaterial(slot.index, slot.base) end)
            if not okNew or not validObj(created) then return false, "create_mid_failed:" .. tostring(created) end
            mid = normalize(created)
            S.skinMids[key] = mid
            S.skinMidBase[key] = slot.baseName
        end
        local okSet, errSet = pcall(function() mid:SetTextureParameterValue(slot.fname, targetTex) end)
        if not okSet then return false, "set_texture_failed:" .. tostring(errSet) end
        local tex = nil
        pcall(function() tex = normalize(mid:K2_GetTextureParameterValue(slot.fname)) end)
        if not validObj(tex) or fullNameOf(tex) ~= fullNameOf(targetTex) then return false, "verify_texture_failed" end
        local now = currentSlotMaterial(comp, slot.index)
        if not validObj(now) or fullNameOf(now) ~= fullNameOf(mid) then return false, "verify_material_failed" end
    end
    return true, "ok"
end

-- =====================================================================
-- Player state / weapon reading
-- =====================================================================
-- The stock sight/magazine come from the RangedWeaponItem blueprint CDO's
-- Resource.Mods (stored there as asset paths).  Resolve those paths through the
-- same loaded-mod catalog we use for the picker.  Return "-" when the blueprint
-- has no default in that category, and "" when the defaults cannot be read
-- safely; the UI only exposes "restore system default" when values are known.
local function defaultModsForItemClass(cls)
    if not validObj(cls) or not S.catalog or not S.catalog.byLower then return "", "" end
    local key = fnameOf(cls)
    if not key then return "", "" end
    local cached = S.defaultMods[key]
    if cached then return cached.scope, cached.mag end
    local cdo = nil
    pcall(function() cdo = normalize(cls:GetCDO()) end)
    if not validObj(cdo) then return "", "" end
    local res = nil
    if not pcall(function() res = cdo.Resource end) or res == nil then return "", "" end
    local mods = nil
    if not pcall(function() mods = res.Mods end) or mods == nil then return "", "" end
    local scope, mag = "-", "-"
    local n = arrayLen(mods)
    local unresolved = 0
    for i = 1, n do
        local raw = nil
        local ok = pcall(function() raw = mods[i] end)
        if not ok or raw == nil then
            unresolved = unresolved + 1
        else
            local nm = normalize(raw)
            local rawName = nil
            if validObj(nm) then rawName = fnameOf(nm) end
            if not rawName then
                local s = strOf(raw)
                rawName = s:match("([^%./\\]+)$") or s:match("([^/\\]+)$")
            end
            local e = rawName and S.catalog.byLower[rawName:lower()] or nil
            if e then
                if e.kind == 3 and scope == "-" then scope = e.name
                elseif e.kind == 1 and mag == "-" then mag = e.name end
            else
                unresolved = unresolved + 1
            end
        end
    end
    if unresolved > 0 then return "", "" end
    S.defaultMods[key] = { scope = scope, mag = mag }
    return scope, mag
end

-- =====================================================================
-- Per-weapon skin bindings (v2.2.7, per-community since v2.2.9)
-- =====================================================================
-- A skin is stored for one concrete weapon item, not for its weapon model.
-- The game recreates /Engine/Transient item objects on every load, so the
-- binding is persisted together with the item's container location and a
-- model/mods fingerprint.  At load that location is resolved back to the
-- item; during play the transient object name (which follows the item across
-- equip/unequip swaps) is used to track it and keep the location current.
local function splitFields(line)
    local fields, start = {}, 1
    while true do
        local pos = line:find("\t", start, true)
        if not pos then
            fields[#fields + 1] = line:sub(start)
            break
        end
        fields[#fields + 1] = line:sub(start, pos - 1)
        start = pos + 1
    end
    return fields
end

local function trimField(v)
    if v == nil then return "" end
    return (tostring(v):match("^%s*(.-)%s*$")) or ""
end

local function itemSkinInfo(item, knownClass)
    local cls = knownClass or weaponClassName(item)
    local dur, ammo, mods = "0", "0", ""
    local okd, d = pcall(function() return item.Durability end)
    if okd and d ~= nil then
        local n = tonumber(tostring(d))
        if n then dur = string.format("%.2f", n) end
    end
    local oka, a = pcall(function() return item:AmmoCount() end)
    if oka and a ~= nil then
        local n = tonumber(tostring(a))
        if n then ammo = tostring(n) end
    end
    local names = modsOf(item)
    mods = table.concat(names, ",")
    return cls, dur, ammo, mods
end

-- v2.2.9: community identity
-- Every community selected in the main menu is a separate save with its own
-- DaytonSaveGame.GameId.  v2.2.8 kept one global ui_skin_items.txt, so loading
-- another community resolved and rewrote the same records to that community's
-- items.  Bindings now live in ui_skin_items_<gameid>.txt.
local function textValue(v)
    if type(v) == "string" then return v end
    if type(v) == "userdata" then
        local ok, s = pcall(function() return v:ToString() end)
        if ok and type(s) == "string" then return s end
    end
    return tostring(v or "")
end

local function guidText(g)
    if g == nil then return nil end
    local parts = {}
    for _, k in ipairs({ "A", "B", "C", "D" }) do
        local ok, n = pcall(function() return tonumber(g[k]) end)
        if not ok or type(n) ~= "number" then return nil end
        if n < 0 then n = n + 4294967296 end
        parts[#parts + 1] = string.format("%08X", n)
    end
    local s = table.concat(parts)
    if s == "00000000000000000000000000000000" then return nil end
    return s
end

local function objectSuffix(obj)
    local n = fullNameOf(obj)
    local s = n and n:match("_(%d+)$")
    return tonumber(s) or -1
end

local function currentCommunityName(pc)
    if not validObj(pc) then return "" end
    local cc, enclave, rec = nil, nil, nil
    pcall(function() cc = normalize(pc.CommunityComponentBp) end)
    if not validObj(cc) then return "" end
    pcall(function() enclave = normalize(cc.CommunityEnclave) end)
    if not validObj(enclave) then return "" end
    pcall(function() rec = enclave.Record end)
    if rec == nil then return "" end
    local ok, name = pcall(function() return rec.DisplayName end)
    if not ok then return "" end
    return trimField(textValue(name))
end

-- Find the in-memory save the game is currently playing.  Inactive community
-- metadata has one DaytonSaveGame object per save; the loaded community gets
-- several freshly deserialized copies, including the highest object index.
-- Prefer a GameId whose save-data display name matches the player's current
-- community (and, among duplicates, the highest object suffix).  The GameId
-- itself stays stable even if the player later renames the community.
local function resolveCommunityScope(pc)
    local name = currentCommunityName(pc)
    S.communityName = name
    local groups, order = {}, {}
    local okList, games = pcall(function() return FindAllOf("DaytonSaveGame") end)
    if okList and type(games) == "table" then
        for _, g in ipairs(games) do
            local gid = nil
            pcall(function() gid = guidText(g.GameId) end)
            if gid then
                local grp = groups[gid]
                if not grp then
                    grp = { key = gid, display = "", maxSuffix = -1, count = 0 }
                    groups[gid] = grp
                    order[#order + 1] = grp
                end
                local disp = ""
                pcall(function() disp = trimField(textValue(g.CommunityDisplayName)) end)
                if disp ~= "" then grp.display = disp end
                local sfx = objectSuffix(g)
                if sfx > grp.maxSuffix then grp.maxSuffix = sfx end
                grp.count = grp.count + 1
            end
        end
    else
        log("community id lookup failed", tostring(games))
    end
    local chosen, chosenSuffix = nil, -1
    local fallback = nil
    for _, grp in ipairs(order) do
        if not fallback or grp.maxSuffix > fallback.maxSuffix then fallback = grp end
        if name ~= "" and grp.display == name and grp.maxSuffix > chosenSuffix then
            chosen, chosenSuffix = grp, grp.maxSuffix
        end
    end
    chosen = chosen or fallback
    local key
    if chosen then
        key = chosen.key
    else
        -- Defensive fallback only: derive a deterministic key from the
        -- community name.  Never fall back to the shared legacy file.
        local h = 5381
        for i = 1, #name do h = (h * 33 + string.byte(name, i)) % 4294967296 end
        local slug = name:gsub("[^%w%-_]", "_"):sub(1, 24)
        if slug == "" then slug = "unknown" end
        key = string.format("name_%s_%08X", slug, h)
    end
    S.communityKey = key
    S.communityStoreFile = skinItemsPrefix .. key .. ".txt"
    log("community skin scope", key, "name=" .. (name ~= "" and name or "-"), "store=" .. key .. ".txt")
    return true
end

local function ensureCommunityScope(pc)
    if S.communityStoreFile then return true end
    return resolveCommunityScope(pc or S.pc)
end

local function readBindingRecordsFrom(path)
    local f = io.open(path, "r")
    if not f then return nil end
    local records = {}
    for line in f:lines() do
        line = line:gsub("\r", "")
        if line ~= "" and line:sub(1, 1) ~= "#" then
            local p = splitFields(line)
            if #p >= 8 then
                local rec = {
                    key = trimField(p[1]),
                    class = trimField(p[2]),
                    container = trimField(p[3]),
                    index = tonumber(trimField(p[4])) or 0,
                    skin = trimField(p[5]),
                    dur = trimField(p[6]),
                    ammo = trimField(p[7]),
                    mods = trimField(p[8]),
                }
                if rec.class ~= "" and SKINS[rec.skin] then
                    if rec.container ~= "main" and rec.container ~= "side"
                        and rec.container ~= "inv" and rec.container ~= "locker" then
                        rec.container, rec.index = "unknown", 0
                    end
                    records[#records + 1] = rec
                end
            end
        end
    end
    f:close()
    return records
end

local function readBindingRecords()
    if not S.communityStoreFile then return nil end
    return readBindingRecordsFrom(S.communityStoreFile)
end

local function writeBindingRecords()
    if not S.communityStoreFile then
        log("skin binding write skipped: no community scope")
        return
    end
    local communityLabel = tostring(S.communityName or ""):gsub("[\t\r\n]", " ")
    local lines = { string.format("# WeaponBench v%s per-item skin bindings | community=%s | name=%s",
        VERSION, tostring(S.communityKey or "?"), communityLabel) }
    for i, rec in ipairs(S.skinRecords) do
        lines[#lines + 1] = table.concat({
            "item" .. i,
            tostring(rec.class or "?"),
            tostring(rec.container or "unknown"),
            tostring(tonumber(rec.index) or 0),
            tostring(rec.skin or ""),
            tostring(rec.dur or ""),
            tostring(rec.ammo or ""),
            tostring(rec.mods or ""),
        }, "\t")
    end
    local ok, err = pcall(function()
        local f = assert(io.open(S.communityStoreFile, "w"))
        f:write(table.concat(lines, "\n") .. "\n")
        f:close()
    end)
    if not ok then log("skin binding store write failed", tostring(err)) end
end

local function playerInventoryItems()
    local out = {}
    if not validObj(S.pawn) then return out end
    local inv = nil
    pcall(function() inv = normalize(S.pawn.Inventory.Inventory) end)
    if not validObj(inv) then return out end
    local ok, raw = pcall(function() return inv:GetItemsCopy() end)
    if not ok or type(raw) ~= "table" then return out end
    for i = 1, arrayLen(raw) do
        local okI, v = pcall(function() return raw[i] end)
        if okI then
            local item = normalize(v)
            if validObj(item) then out[i] = item end
        end
    end
    return out
end

local function bindingForWeapon(item)
    if not validObj(item) then return nil end
    local n = fullNameOf(item)
    if not n then return nil end
    local rec = S.skinBindings[n]
    if rec and SKINS[rec.skin] then return rec end
    return nil
end

-- Find an unbound item for a persisted record when its recorded location no
-- longer holds it.  Exact mods are preferred; a bare model match is accepted
-- only when there is exactly one candidate, so two identical weapons are never
-- given the same skin by accident.
local function fallbackCandidate(rec, invItems, lockerByIdx, used)
    local function acceptable(it)
        if not validObj(it) then return false end
        local n = fullNameOf(it)
        if not n or used[n] then return false end
        return weaponClassName(it) == rec.class
    end
    local exact = nil
    local function consider(container, idx, it)
        if not acceptable(it) then return end
        local _, _, _, mods = itemSkinInfo(it)
        if (rec.mods or "") ~= "" and mods == rec.mods then
            if not exact then exact = { it, container, idx } end
        end
    end
    for tab = 0, 1 do
        local w = getWeapon(tab)
        if validObj(w) then consider((tab == 0) and "main" or "side", (tab == 0) and 1 or 5, w) end
    end
    for i, it in pairs(invItems) do consider("inv", i, it) end
    for i, it in pairs(lockerByIdx) do consider("locker", i, it) end
    if exact then return exact[1], exact[2], exact[3] end
    local any = {}
    for tab = 0, 1 do
        local w = getWeapon(tab)
        if acceptable(w) then any[#any + 1] = { w, (tab == 0) and "main" or "side", (tab == 0) and 1 or 5 } end
    end
    for i, it in pairs(invItems) do if acceptable(it) then any[#any + 1] = { it, "inv", i } end end
    for i, it in pairs(lockerByIdx) do if acceptable(it) then any[#any + 1] = { it, "locker", i } end end
    if #any == 1 then return any[1][1], any[1][2], any[1][3] end
    return nil
end

-- Strict resolution for a record with no usable location: the same model and
-- exactly the same mods, and only when exactly one unbound item matches.
-- This prevents an unresolved record from stealing an identical weapon that
-- is still tracked by another record.
local function exactModsCandidate(rec, invItems, lockerByIdx, used)
    local found = nil
    local function consider(container, idx, it)
        if not validObj(it) then return end
        local n = fullNameOf(it)
        if not n or used[n] then return end
        if weaponClassName(it) ~= rec.class then return end
        local _, _, _, mods = itemSkinInfo(it)
        if mods ~= (rec.mods or "") then return end
        if found then
            found.multiple = true
            return
        end
        found = { it = it, container = container, index = idx }
    end
    for tab = 0, 1 do
        local w = getWeapon(tab)
        if validObj(w) then consider((tab == 0) and "main" or "side", (tab == 0) and 1 or 5, w) end
    end
    for i, it in pairs(invItems) do consider("inv", i, it) end
    for i, it in pairs(lockerByIdx) do consider("locker", i, it) end
    if found and not found.multiple then return found.it, found.container, found.index end
    return nil
end

local function initSkinBindings(force)
    S.skinBindings, S.skinRecords = {}, {}
    S.lastSkinTrack, S.lastLockerTrack = 0, 0
    ensureCommunityScope(S.pc)
    local records = readBindingRecords()
    local mustWrite = false
    -- Legacy global files are intentionally NOT read automatically: they mix
    -- communities.  To migrate an old file into exactly one community, create
    -- ui_claim_legacy_skins.txt, load the intended community once, then remove
    -- the marker (the mod removes it automatically after the import).
    local claimRequested = false
    local claim = io.open(legacyClaimPath, "r")
    if claim then
        claim:close()
        claimRequested = true
    end
    if claimRequested then
        if records == nil then
            local legacyRecords = readBindingRecordsFrom(legacySkinItemsPath)
            if legacyRecords and #legacyRecords > 0 then
                records = legacyRecords
                mustWrite = true
                log("claimed legacy per-item skins for this community", #records, S.communityKey)
            elseif S.skinStore and next(S.skinStore) then
                log("claimed legacy class skins for this community", #sortedKeys(S.skinStore), S.communityKey)
            else
                log("legacy claim requested but no legacy skin records were found")
            end
        else
            log("legacy claim ignored: this community already has its own skin store")
        end
        os.remove(legacyClaimPath)
    elseif records == nil then
        local legacyProbe = io.open(legacySkinItemsPath, "r")
        if legacyProbe then
            legacyProbe:close()
            log("legacy global skin store is quarantined; create ui_claim_legacy_skins.txt in the intended community to import it")
        end
    end
    local invItems = playerInventoryItems()
    local invValid = 0
    for _, it in pairs(invItems) do if validObj(it) then invValid = invValid + 1 end end
    local lockerByIdx = {}
    for _, it in ipairs(lockerItems()) do
        if it.index then lockerByIdx[it.index] = it.obj end
    end
    if records ~= nil and invValid == 0 and not force then
        local needsInv = false
        for _, rec in ipairs(records) do
            if rec.container == "inv" then needsInv = true; break end
        end
        if needsInv then
            return false
        end
    end
    if records == nil then
        records = {}
        if claimRequested then
            local legacy = sortedKeys(S.skinStore)
            for _, cls in ipairs(legacy) do
                local skin = S.skinStore[cls]
                if SKINS[skin] then
                    local chosen, container, idx = nil, "unknown", 0
                    for tab = 0, 1 do
                        local w = getWeapon(tab)
                        if validObj(w) and weaponClassName(w) == cls then
                            chosen, container, idx = w, (tab == 0) and "main" or "side", (tab == 0) and 1 or 5
                            break
                        end
                    end
                    if not chosen then
                        for i, it in pairs(invItems) do
                            if validObj(it) and weaponClassName(it) == cls then
                                chosen, container, idx = it, "inv", i
                                break
                            end
                        end
                    end
                    if not chosen then
                        for i, it in pairs(lockerByIdx) do
                            if validObj(it) and weaponClassName(it) == cls then
                                chosen, container, idx = it, "locker", i
                                break
                            end
                        end
                    end
                    if chosen then
                        local _, dur, ammo, mods = itemSkinInfo(chosen)
                        records[#records + 1] = { class = cls, container = container, index = idx, skin = skin, dur = dur, ammo = ammo, mods = mods }
                    else
                        log("legacy skin could not be migrated", cls, skin)
                    end
                end
            end
            mustWrite = true
            log("migrated legacy class skins to per-item bindings", #records, "of", #legacy)
        end
    end
    local used = {}
    local known, unknown = {}, {}
    for _, rec in ipairs(records) do
        if rec.container == "unknown" then unknown[#unknown + 1] = rec else known[#known + 1] = rec end
    end
    local claimed = {}
    local function claim(rec, item, container, idx)
        if not validObj(item) or claimed[rec] then return false end
        local n = fullNameOf(item)
        if not n or used[n] then return false end
        used[n] = true
        claimed[rec] = true
        local cls, dur, ammo, mods = itemSkinInfo(item)
        if rec.class ~= cls or rec.container ~= container or rec.index ~= idx
            or rec.dur ~= dur or rec.ammo ~= ammo or rec.mods ~= mods then
            mustWrite = true
        end
        rec.class, rec.dur, rec.ammo, rec.mods = cls, dur, ammo, mods
        rec.container, rec.index, rec.itemName = container, idx, n
        S.skinBindings[n] = rec
        return true
    end
    local function exactAt(rec)
        if rec.container == "main" then
            local w = getWeapon(0)
            if validObj(w) and weaponClassName(w) == rec.class then return w, "main", 1 end
        elseif rec.container == "side" then
            local w = getWeapon(1)
            if validObj(w) and weaponClassName(w) == rec.class then return w, "side", 5 end
        elseif rec.container == "inv" then
            local it = invItems[rec.index]
            if validObj(it) and weaponClassName(it) == rec.class then return it, "inv", rec.index end
        elseif rec.container == "locker" then
            local it = lockerByIdx[rec.index]
            if validObj(it) and weaponClassName(it) == rec.class then return it, "locker", rec.index end
        end
        return nil
    end
    -- Pass 1: every record whose exact recorded location still holds the right
    -- model claims it before any fallback.  This stops an unknown record from
    -- stealing a weapon that another record is still tracking.
    for _, rec in ipairs(known) do
        local item, container, idx = exactAt(rec)
        if item then claim(rec, item, container, idx) end
    end
    -- Pass 2: known-location records whose item moved may search remaining
    -- unbound items (exact mods first, then a unique model match).
    for _, rec in ipairs(known) do
        if not claimed[rec] then
            local item, container, idx = fallbackCandidate(rec, invItems, lockerByIdx, used)
            if item then claim(rec, item, container, idx) end
        end
    end
    -- Pass 3: records with no usable location only match a unique item with
    -- exactly the same mods.  Unidentified records are kept unresolved instead
    -- of being dropped, so a skin choice is not lost.
    for _, rec in ipairs(unknown) do
        if not claimed[rec] then
            local item, container, idx = exactModsCandidate(rec, invItems, lockerByIdx, used)
            if item then claim(rec, item, container, idx) end
        end
    end
    local finalRecords = {}
    local unresolvedCount = 0
    for _, rec in ipairs(records) do
        if claimed[rec] then
            finalRecords[#finalRecords + 1] = rec
        else
            if rec.container ~= "unknown" or rec.index ~= 0 or rec.itemName ~= nil then
                mustWrite = true
            end
            rec.container, rec.index, rec.itemName = "unknown", 0, nil
            finalRecords[#finalRecords + 1] = rec
            unresolvedCount = unresolvedCount + 1
            log("skin binding unresolved (kept)", rec.class, rec.skin, "mods=" .. tostring(rec.mods or ""))
        end
    end
    S.skinRecords = finalRecords
    S.skinBindingsLoaded = true
    S.lastLockerTrack = os.clock()
    -- Bindings (and thus the equipped weapon's displayed skin) are final now;
    -- publish even while the workbench is hidden so the state file and the
    -- overlay's hidden readiness/cursor logic never see a stale default skin.
    S.stateDirty = true
    if mustWrite then writeBindingRecords() end
    log("per-item skin bindings ready", #S.skinRecords, "records", unresolvedCount, "unresolved")
    return true
end

local function setSkinBinding(item, skin, tab)
    if not validObj(item) then return end
    local n = fullNameOf(item)
    if not n then return end
    local rec = S.skinBindings[n]
    if skin == nil or skin == "" or skin == "default" then
        if rec then
            for i = #S.skinRecords, 1, -1 do
                if S.skinRecords[i] == rec then table.remove(S.skinRecords, i) end
            end
            S.skinBindings[n] = nil
            writeBindingRecords()
        end
        return
    end
    if not SKINS[skin] then return end
    local cls, dur, ammo, mods = itemSkinInfo(item)
    local container = (tab == 0) and "main" or "side"
    if not rec then
        rec = { class = cls, container = container, index = (tab == 0) and 1 or 5, skin = skin, dur = dur, ammo = ammo, mods = mods, itemName = n }
        S.skinBindings[n] = rec
        S.skinRecords[#S.skinRecords + 1] = rec
    else
        rec.skin, rec.class, rec.container, rec.index = skin, cls, container, (tab == 0) and 1 or 5
        rec.dur, rec.ammo, rec.mods = dur, ammo, mods
    end
    writeBindingRecords()
end

-- Build one lookup table for unresolved records.  The old code called
-- exactModsCandidate once per unresolved record, and every call re-read
-- GetMods/durability/ammo from every carried/locker weapon (O(records x items)).
-- With 45 records this was the 70-80ms spike every two seconds.  We now
-- inspect each unbound weapon once and index it by model+mods (O(items)).
local function buildPendingCandidates(invItems, lockerByIdx, boundNames, wantedClasses)
    local index = {}
    local function add(item, container, idx)
        if not validObj(item) then return end
        -- Filter by model before reading durability/ammo/mods.  The previous
        -- version called itemSkinInfo (including GetMods) on every locker item,
        -- even though only a handful of models were actually wanted.
        local cls = weaponClassName(item)
        if not cls or cls == "?" or not wantedClasses[cls] then return end
        local n = fullNameOf(item)
        if not n or boundNames[n] then return end
        local _, _, _, mods = itemSkinInfo(item, cls)
        local key = cls .. "|" .. tostring(mods or "")
        local list = index[key]
        if not list then list = {}; index[key] = list end
        list[#list + 1] = { item = item, name = n, container = container, index = idx }
    end
    for tab = 0, 1 do
        local w = getWeapon(tab)
        if validObj(w) then add(w, (tab == 0) and "main" or "side", (tab == 0) and 1 or 5) end
    end
    for i, it in pairs(invItems) do add(it, "inv", i) end
    for i, it in pairs(lockerByIdx) do add(it, "locker", i) end
    return index
end

-- Keep the persisted container location (main/side/inventory/locker) in sync
-- while the game is running.  The transient object name identifies the item
-- across swaps; the locker is only re-read when needed or every two seconds.
local function trackSkinBindings()
    if not S.skinBindingsLoaded or #S.skinRecords == 0 then return end
    local now = os.clock()
    if (now - (S.lastSkinTrack or 0)) < SKIN_TRACK_INTERVAL then return end
    S.lastSkinTrack = now
    local loc = {}
    local invByIdx = {}
    local boundNames = {}
    for n in pairs(S.skinBindings) do boundNames[n] = true end
    for tab = 0, 1 do
        local w = getWeapon(tab)
        if validObj(w) then
            local n = fullNameOf(w)
            if n then loc[n] = { container = (tab == 0) and "main" or "side", index = (tab == 0) and 1 or 5 } end
        end
    end
    for i, it in pairs(playerInventoryItems()) do
        if validObj(it) then
            invByIdx[i] = it
            local n = fullNameOf(it)
            if n then loc[n] = { container = "inv", index = i } end
        end
    end
    local lockerLoc = nil
    local lockerByIdxNow = nil
    local pendingIndex = nil
    local wantedClasses = nil
    local function ensureLocker()
        if lockerLoc then return end
        lockerLoc = {}
        lockerByIdxNow = {}
        for _, it in ipairs(lockerItems()) do
            lockerByIdxNow[it.index or 0] = it.obj
            local n = fullNameOf(it.obj)
            if n then lockerLoc[n] = { container = "locker", index = it.index or 0 } end
        end
    end
    local early = S.readySince and ((now - S.readySince) < SKIN_SETTLE_WINDOW)
    local function matches(rec, item)
        if not validObj(item) then return false end
        if weaponClassName(item) ~= rec.class then return false end
        local _, _, _, mods = itemSkinInfo(item)
        if (rec.mods or "") ~= "" and mods ~= rec.mods then return false end
        return true
    end
    local refreshLocker = (now - (S.lastLockerTrack or 0)) >= SKIN_LOCKER_INTERVAL
    for _, rec in ipairs(S.skinRecords) do
        local handled = false
        -- A record kept from an earlier load with no usable location may be
        -- matched again if exactly one unbound item has the same model and
        -- the exact same mods.  The locker is refreshed on the normal 2s
        -- cadence; equipment and the carried inventory are always current.
        if not rec.itemName then
            if refreshLocker then
                ensureLocker()
                if not pendingIndex then
                    if not wantedClasses then
                        wantedClasses = {}
                        for _, pendingRec in ipairs(S.skinRecords) do
                            if not pendingRec.itemName then wantedClasses[pendingRec.class or ""] = true end
                        end
                    end
                    pendingIndex = buildPendingCandidates(invByIdx, lockerByIdxNow or {}, boundNames, wantedClasses)
                end
                local candidates = pendingIndex[(rec.class or "") .. "|" .. tostring(rec.mods or "")]
                if candidates and #candidates == 1 then
                    local c = candidates[1]
                    if validObj(c.item) and not boundNames[c.name] then
                        boundNames[c.name] = true
                        rec.itemName, rec.container, rec.index = c.name, c.container, c.index
                        local cls, dur, ammo, mods = itemSkinInfo(c.item)
                        rec.class, rec.dur, rec.ammo, rec.mods = cls, dur, ammo, mods
                        S.skinBindings[c.name] = rec
                        S.skinBindingsDirty = true
                    end
                end
            end
            handled = true
        end
        -- While the save is settling, transient item names may be reassigned
        -- by the game.  Re-adopt the matching item at the recorded location
        -- instead of following a stale name to another weapon.
        if not handled and early then
            local cItem = nil
            if rec.container == "main" then cItem = getWeapon(0)
            elseif rec.container == "side" then cItem = getWeapon(1)
            elseif rec.container == "inv" then cItem = invByIdx[rec.index]
            elseif rec.container == "locker" then
                ensureLocker()
                cItem = lockerByIdxNow and lockerByIdxNow[rec.index] or nil
            end
            if matches(rec, cItem) then
                local nn = fullNameOf(cItem)
                if nn and rec.itemName ~= nn then
                    rec.itemName = nn
                    S.skinBindingsDirty = true
                end
                handled = true
            end
        end
        if not handled then
            local n = rec.itemName
            local l = n and loc[n] or nil
            if not l then
                if refreshLocker then
                    ensureLocker()
                    l = n and lockerLoc[n] or nil
                    if not l then
                        if rec.container ~= "unknown" then S.skinBindingsDirty = true end
                        rec.container, rec.index = "unknown", 0
                    end
                end
            end
            if l and (rec.container ~= l.container or rec.index ~= l.index) then
                rec.container, rec.index = l.container, l.index
                S.skinBindingsDirty = true
            end
        end
    end
    if refreshLocker then S.lastLockerTrack = now end
    if S.skinBindingsDirty then
        writeBindingRecords()
        S.skinBindingsDirty = false
    end
end

local function readWeapon(tab)
    local w = getWeapon(tab)
    if not w then return nil end
    local info = { className = "?", magSize = 0, ammo = 0, zoom = "-", suppressed = false, brake = false, muzzle = {}, scope = "-", mag = "-", fireMask = 0, fireBurst = 1, fireMode = "-", skin = "default", defaultScope = "", defaultMag = "" }
    local itemClass = nil
    pcall(function()
        local cls = normalize(w:GetRangedWeaponItemClass())
        if validObj(cls) then itemClass = cls; info.className = fnameOf(cls) or "?" end
    end)
    if itemClass then info.defaultScope, info.defaultMag = defaultModsForItemClass(itemClass) end
    local modNames = modsOf(w)
    for _, n in ipairs(modNames) do
        local c = S.catalog and S.catalog.map[n]
        if c then
            if c.kind == 2 then info.muzzle[#info.muzzle + 1] = n
            elseif c.kind == 3 and info.scope == "-" then info.scope = n
            elseif c.kind == 1 and info.mag == "-" then info.mag = n end
        end
    end
    table.sort(info.muzzle)
    pcall(function()
        local rw = normalize(w:GetWeapon())
        if validObj(rw) then
            local st = normalize(rw:GetStats())
            if validObj(st) then
                local okMag, mag = pcall(function() return st:GetMagazineSize() end)
                if okMag then info.magSize = tonumber(mag) or info.magSize end
                local okZ, z = pcall(function() return st:GetZoomMode() end)
                if okZ then info.zoom = strOf(z) end
                local okS, v = pcall(function() return st:Getsuppressed() end)
                if okS then info.suppressed = v == true end
                local okB, b = pcall(function() return st:GetMuzzleBrake() end)
                if okB then info.brake = b == true end
            end
            local fi = fireInfo(rw)
            info.fireMask, info.fireBurst, info.fireMode = fi.mask, fi.burst, fi.code
        end
        local okA, a = pcall(function() return w:AmmoCount() end)
        if okA then info.ammo = tonumber(a) or 0 end
    end)
    local rec = bindingForWeapon(w)
    if rec then info.skin = rec.skin end
    return info
end

local function publish(force)
    local now = os.clock()
    if not force and not S.stateDirty then
        -- While the UI is hidden there is no consumer for changing parts,
        -- ammo, catalog, or muzzle rows.  Only readiness/notice transitions
        -- (stateDirty) are published; ShowOverlay sets ui_view.txt=1 and the
        -- next tick forces a full fresh publication for the visible UI.
        if not S.overlayVisible then return end
        if S.lastPublish and (now - S.lastPublish) < STATE_PUBLISH_INTERVAL then return end
    end
    S.lastPublish = now
    local lines = { "STATE\t1" }
    if S.ready and validObj(S.pc) and validObj(S.eq) and validObj(S.locker) then
        local parts, order, stock, chemicals = scanLocker()
        lines[#lines + 1] = "READY\t1"
        lines[#lines + 1] = "PARTS\t" .. tostring(parts)
        lines[#lines + 1] = "CHEMICALS\t" .. tostring(chemicals)
        for _, name in ipairs(order) do
            lines[#lines + 1] = "MUZZLE\t" .. name .. "\t" .. tostring(stock[name].count)
        end
        if S.catalog then
            for _, n in ipairs(S.catalog.scopes) do lines[#lines + 1] = "SCOPE\t" .. n end
            for _, n in ipairs(S.catalog.mags) do lines[#lines + 1] = "MAG\t" .. n end
        end
        for tab = 0, 1 do
            local info = readWeapon(tab)
            if info then
                local mz = (#info.muzzle > 0) and table.concat(info.muzzle, ",") or "-"
                lines[#lines + 1] = string.format("WEAPON\t%d\t%s\t%d\t%d\t%s\t%d\t%d\t%s\t%s\t%s\t%d\t%d\t%s\t%s\t%s\t%s",
                    tab, info.className, info.magSize, info.ammo, info.zoom, info.suppressed and 1 or 0, info.brake and 1 or 0, info.scope, info.mag, mz,
                    info.fireMask, info.fireBurst, info.fireMode, info.skin, info.defaultScope, info.defaultMag)
            else
                lines[#lines + 1] = string.format("WEAPON\t%d\tNONE", tab)
            end
        end
    else
        lines[#lines + 1] = "READY\t0"
    end
    lines[#lines + 1] = string.format("NOTICE\t%d\t%s\t%s", S.noticeId, S.noticeCode, S.noticeDetail)
    lines[#lines + 1] = "END"
    local text = table.concat(lines, "\n") .. "\n"
    -- Avoid waking the overlay process and rewriting the state file when
    -- nothing changed.  The UI compares the full raw text on every visible
    -- poll, so byte-identical rewrites were wasted work.
    if text == S.lastStateText then
        S.stateDirty = false
        return
    end
    S.lastStateText = text
    local ok, err = pcall(function()
        local f = assert(io.open(statePath, "w"))
        f:write(text)
        f:close()
    end)
    if not ok then
        S.stateDirty = true
        log("state write failed", tostring(err))
    else
        S.stateDirty = false
    end
end

local function findStack(className)
    for _, it in ipairs(lockerItems()) do
        if it.name == className and it.count > 0 then return it end
    end
end

local function findAnyStack(className)
    for _, it in ipairs(lockerItems()) do
        if it.name == className then return it end
    end
end

-- Return the replaced muzzle to the community supply locker.
local function returnMuzzleToLocker(className)
    local entry = S.catalog and S.catalog.map[className]
    if not entry or entry.kind ~= 2 or not validObj(entry.cls) then return false, "unknown muzzle class " .. tostring(className) end
    local stack = findAnyStack(className)
    if stack then
        local newCount = stack.count + 1
        local ok, err = pcall(function() stack.obj.StackInfo.StackCount = newCount end)
        if not ok then return false, "stack write failed: " .. tostring(err) end
        return true, "stack " .. tostring(stack.count) .. "->" .. tostring(newCount)
    end
    local instCls = StaticFindObject("/Script/DaytonGame.RangedWeaponModItemInstance")
    if not validObj(instCls) then return false, "RangedWeaponModItemInstance class not found" end
    local okC, inst = pcall(function() return StaticConstructObject(instCls, S.locker, 0, 64, 0, nil, false, false, nil) end)
    if not okC or not validObj(inst) then return false, "construct failed: " .. tostring(inst) end
    local okCls = pcall(function() inst.RangedWeaponModItemClass = entry.cls end)
    local okStack = pcall(function() inst.StackInfo.StackCount = 1 end)
    if not okCls or not okStack then return false, "initialize failed" end
    local okAdd, added = pcall(function() return S.locker:TryAddItem(inst, 0, false) end)
    if not okAdd or added ~= true then return false, "TryAddItem failed: " .. tostring(added) end
    return true, "new item instance"
end

-- Deduct a number of units from stacks of one miscellaneous item class.
-- Returns success and the list of touched stacks so the caller can refund.
local function consumeStackClass(className, amount)
    local remaining = amount
    local touched = {}
    for _, it in ipairs(lockerItems()) do
        if remaining <= 0 then break end
        if it.name == className and it.count > 0 then
            local take = math.min(it.count, remaining)
            local newCount = it.count - take
            local ok = pcall(function() it.obj.StackInfo.StackCount = newCount end)
            if not ok then
                for _, t in ipairs(touched) do pcall(function() t.obj.StackInfo.StackCount = t.count end) end
                return false, touched
            end
            touched[#touched + 1] = { obj = it.obj, count = it.count }
            remaining = remaining - take
        end
    end
    if remaining > 0 then
        for _, t in ipairs(touched) do pcall(function() t.obj.StackInfo.StackCount = t.count end) end
        return false, touched
    end
    return true, touched
end

local function refundTouched(touched)
    for _, t in ipairs(touched or {}) do pcall(function() t.obj.StackInfo.StackCount = t.count end) end
end

-- =====================================================================
-- Existing attachment flow
-- =====================================================================
local function handleAddMuzzle(tab, className)
    if not S.ready then notice("ERR_NOT_READY", "-"); return end
    local w = getWeapon(tab)
    if not w then notice("ERR_NO_WEAPON", "-"); return end
    local entry = S.catalog and S.catalog.map[className]
    if not entry or entry.kind ~= 2 then notice("ERR_BAD_CLASS", className); return end
    local _, modSet = modsOf(w)
    if modSet[className] then notice("ERR_ALREADY", className); return end
    local stack = findStack(className)
    if not stack then notice("ERR_NO_STOCK", className); return end
    local out = {}
    local ok, err = pcall(function() w:AddMod(entry.cls, out) end)
    if not ok then log("AddMod failed", tostring(err)); notice("ERR_FAILED", className); return end
    local _, afterSet = modsOf(w)
    if not afterSet[className] then notice("ERR_FAILED", className); return end
    local okSet, errSet = pcall(function() stack.obj.StackInfo.StackCount = stack.count - 1 end)
    if not okSet then
        log("stock deduct failed", tostring(errSet))
        local replaced = normalize(out.OutReplacedMod)
        if validObj(replaced) then pcall(function() w:AddMod(replaced, {}) end) end
        notice("ERR_STOCK_WRITE", className)
        return
    end
    local replaced = normalize(out.OutReplacedMod)
    local oldName = validObj(replaced) and fnameOf(replaced) or nil
    if oldName then
        local okRefund, reason = returnMuzzleToLocker(oldName)
        if not okRefund then
            log("old muzzle refund failed", oldName, tostring(reason))
            local okBack = pcall(function() w:AddMod(replaced, {}) end)
            pcall(function() stack.obj.StackInfo.StackCount = stack.count end)
            if okBack then notice("ERR_REFUND", oldName) else notice("ERR_REFUND_ROLLBACK", oldName) end
            return
        end
        log("old muzzle returned to community locker", oldName, reason)
    end
    log("muzzle added", tab, className, "replaced", oldName or "none")
    notice("OK_ADD", className .. "|" .. tostring(tab) .. "|" .. (oldName or "-"))
end

-- =====================================================================
-- Confirm: attachments + skin (fire mode is no longer modifiable)
-- =====================================================================
local function handleConfirm(tab, desiredScope, desiredMag, desiredSkin)
    if not S.ready then notice("ERR_NOT_READY", "-"); return end
    log("confirm begin", tostring(tab), tostring(desiredScope), tostring(desiredMag), tostring(desiredSkin))
    local w = getWeapon(tab)
    if not w then notice("ERR_NO_WEAPON", "-"); return end
    if not S.catalog then notice("ERR_NOT_READY", "-"); return end
    local function kindOk(name, kind, noneAllowed)
        if name == "-" then return noneAllowed end
        local e = S.catalog.map[name]
        return e ~= nil and e.kind == kind
    end
    if not kindOk(desiredScope, 3, true) then notice("ERR_BAD_CLASS", tostring(desiredScope)); return end
    if not kindOk(desiredMag, 1, true) then notice("ERR_BAD_CLASS", tostring(desiredMag)); return end
    local _, modSet = modsOf(w)
    local cur = readWeapon(tab)
    if not cur then notice("ERR_NO_WEAPON", "-"); return end
    if desiredSkin == nil or desiredSkin == "" then desiredSkin = "-" end
    local changeScope = desiredScope ~= cur.scope
    local changeMag = desiredMag ~= cur.mag
    local changeSkin = (desiredSkin ~= "-") and (desiredSkin ~= cur.skin)
    if not changeScope and not changeMag and not changeSkin then notice("NO_CHANGES", "-"); return end

    if changeSkin and desiredSkin ~= "default" and not SKINS[desiredSkin] then
        notice("ERR_BAD_SKIN", tostring(desiredSkin)); return
    end
    -- Some weapons already use one of our palette textures as their native
    -- body Diffuse (for example the Arctic Warfare rifle uses the snow slot).
    -- Applying it would charge a Chemical for no visible change, so report it
    -- as a no-op instead.  Only the paintable body slots are compared; the
    -- sight/optic slots are deliberately not part of a skin.
    if changeSkin and desiredSkin ~= "default" and cur.skin == "default" then
        local comp = weaponComponent(tab)
        local target = findSkinTexture(desiredSkin)
        local body = weaponBodySlots(comp)
        local same = validObj(target) and (#body > 0)
        if same then
            for _, slot in ipairs(body) do
                local e = diffuseEntry(slot.base)
                local orig = nil
                if e then pcall(function() orig = normalize(e.ParameterValue) end) end
                if not (validObj(orig) and fullNameOf(orig) == fullNameOf(target)) then
                    same = false
                    break
                end
            end
        end
        if same then notice("ERR_SKIN_SAME", desiredSkin); return end
    end

    local partsCost = (changeScope and 10 or 0) + (changeMag and 10 or 0)
    local chemCost = changeSkin and 1 or 0
    local parts, _, _, chemicals = scanLocker()
    if parts < partsCost then notice("ERR_PARTS", tostring(partsCost) .. "|" .. tostring(parts)); return end
    if chemicals < chemCost then notice("ERR_CHEM", tostring(chemCost) .. "|" .. tostring(chemicals)); return end

    local applied = {}
    local rollback = {}
    local function applyAttachment(desired, current)
        if desired == current then return true end
        if desired == "-" then
            -- A blueprint without a stock sight in this category uses no mod at
            -- all.  "Restore system default" then means removing the installed
            -- scope/magazine with the native RemoveMod(ModType) call.
            local curEntry = S.catalog.map[current]
            if not curEntry then return false end
            local ok, removed = pcall(function() return w:RemoveMod(curEntry.modtype) end)
            if not ok or removed ~= true then return false end
            local _, setNow = modsOf(w)
            if setNow[current] then return false end
            applied[#applied + 1] = { new = "-", old = current }
            rollback[#rollback + 1] = function()
                if current ~= "-" then pcall(function() w:AddMod(curEntry.cls, {}) end) end
            end
            return true
        end
        local desiredEntry = S.catalog.map[desired]
        if not desiredEntry then return false end
        local out = {}
        local ok = pcall(function() w:AddMod(desiredEntry.cls, out) end)
        if not ok then return false end
        local _, setNow = modsOf(w)
        if not setNow[desired] then return false end
        applied[#applied + 1] = { new = desired, old = current }
        rollback[#rollback + 1] = function()
            if current ~= "-" then
                local curEntry = S.catalog.map[current]
                if curEntry then pcall(function() w:AddMod(curEntry.cls, {}) end) end
            else
                pcall(function() w:RemoveMod(desiredEntry.modtype) end)
            end
        end
        return true
    end

    if changeScope and not applyAttachment(desiredScope, cur.scope) then notice("ERR_FAILED", "-"); return end
    if changeMag and not applyAttachment(desiredMag, cur.mag) then
        for i = #rollback, 1, -1 do rollback[i]() end
        notice("ERR_FAILED", "-"); return
    end

    if changeSkin then
        local comp = weaponComponent(tab)
        local okS, reason = applySkinToComponent(comp, desiredSkin)
        if not okS then
            log("skin change failed", tostring(desiredSkin), tostring(reason))
            for i = #rollback, 1, -1 do rollback[i]() end
            notice("ERR_SKIN", tostring(desiredSkin) .. "|" .. tostring(reason)); return
        end
        rollback[#rollback + 1] = function() applySkinToComponent(comp, cur.skin) end
    end

    -- Settle resources only after every requested edit succeeded.
    local okParts, touchedParts = true, {}
    if partsCost > 0 then okParts, touchedParts = consumeStackClass("MiscItemParts_C", partsCost) end
    local okChem, touchedChem = true, {}
    if okParts and chemCost > 0 then okChem, touchedChem = consumeStackClass("MiscItemReagents_C", chemCost) end
    if not okParts or not okChem then
        if not okParts then notice("ERR_PARTS_WRITE", tostring(partsCost) .. "|" .. tostring(parts)) end
        if not okChem then notice("ERR_CHEM_WRITE", tostring(chemCost) .. "|" .. tostring(chemicals)) end
        -- Refund any resource that did get deducted, then undo every edit.
        if okParts then refundTouched(touchedParts) end
        if okChem then refundTouched(touchedChem) end
        for i = #rollback, 1, -1 do rollback[i]() end
        return
    end

    -- Persist the skin for this concrete weapon item.  Other weapons of the
    -- same model are deliberately left alone.
    if changeSkin then
        setSkinBinding(w, desiredSkin, tab)
    end

    local detail = {}
    if changeScope then detail[#detail + 1] = "scope=" .. desiredScope end
    if changeMag then detail[#detail + 1] = "mag=" .. desiredMag end
    if changeSkin then detail[#detail + 1] = "skin=" .. desiredSkin end
    detail[#detail + 1] = "cost=" .. tostring(partsCost)
    detail[#detail + 1] = "chem=" .. tostring(chemCost)
    log("confirmed", tab, table.concat(detail, ","), "parts -" .. tostring(partsCost), "chemicals -" .. tostring(chemCost))
    notice("OK_CONFIRM", table.concat(detail, ";"))
end

-- Re-apply purchased skins without charging again. This is what makes a
-- cosmetic choice survive a save reload or an equip change even if the base
-- game resets transient material or component properties.
local function ensureCustomizations(force)
    if not S.ready or not S.skinBindingsLoaded then return end
    local now = os.clock()
    if not force and (now - (S.lastReapply or 0)) < 0.4 then return end
    S.lastReapply = now
    for tab = 0, 1 do
        local w = getWeapon(tab)
        if validObj(w) then
            local cls = weaponClassName(w)
            local rec = bindingForWeapon(w)
            local wantSkin = rec and rec.skin or nil
            local comp = weaponComponent(tab)
            if wantSkin then
                local def = SKINS[wantSkin]
                local targetReady = targetSkinReady(wantSkin)
                local fallbackAllowed = def and def.fallback and S.readySince and
                    ((now - S.readySince) >= SKIN_FALLBACK_DELAY)
                if validObj(comp) and (targetReady or fallbackAllowed) and not isSkinApplied(comp, wantSkin) then
                    local ok, reason = applySkinToComponent(comp, wantSkin)
                    if not ok then
                        log("reapply skin failed", cls, wantSkin, tostring(reason))
                    elseif targetReady then
                        log("replay skin applied", cls, wantSkin, string.format("+%.1fs", now - (S.readySince or now)))
                    end
                end
            elseif validObj(comp) then
                -- No stored skin for the current weapon: remove any dynamic
                -- materials we still have on the component (including stale
                -- body slots from a previous weapon).  Sight slots are never
                -- painted, so they remain untouched.
                if hasActiveSkinMid(comp) then
                    local ok, reason = applySkinToComponent(comp, "default")
                    if not ok then log("clear stale skin failed", cls, tostring(reason)) end
                end
            end
        end
    end
end

local function splitTabs(line)
    local parts = {}
    for p in (line .. "\t"):gmatch("(.-)\t") do parts[#parts + 1] = p end
    return parts
end

-- Reapply persisted customizations on the game thread. The async tick only
-- schedules this; it never calls material/component methods directly.
local reapplyQueued = false
local function queueReapply()
    if reapplyQueued or not S.ready then return end
    local now = os.clock()
    if (now - (S.lastReapply or 0)) < 0.4 then return end
    S.lastReapply = now
    reapplyQueued = true
    ExecuteInGameThread(function()
        local ok, err = pcall(ensureCustomizations, true)
        if not ok then log("reapply error", tostring(err)) end
        reapplyQueued = false
    end)
end

local function processCommand(line)
    local p = splitTabs(line)
    local action = p[2]
    local tab = tonumber(p[3]) or 0
    if action == "ADD_MUZZLE" then
        handleAddMuzzle(tab, p[4] or "")
    elseif action == "CONFIRM" then
        -- New format: id, CONFIRM, tab, scope, magazine, skin.
        -- Old v2.2.1 clients also sent a fire-mode field before skin; that
        -- field is ignored here and fire modes are never modified.
        local desiredSkin = p[7]
        if desiredSkin == nil or desiredSkin == "" then desiredSkin = p[6] or "-" end
        handleConfirm(tab, p[4] or "-", p[5] or "-", desiredSkin)
    else
        notice("ERR_COMMAND", tostring(action))
    end
end

local function resolveComponents()
    if not validObj(S.pawn) then return end
    S.longarm, S.sidearm = nil, nil
    pcall(function() S.longarm = normalize(S.pawn.LongarmSkeletal) end)
    pcall(function() S.sidearm = normalize(S.pawn.SidearmSkeletal) end)
end

local function tick()
    local viewNow = overlayVisibleNow()
    if viewNow ~= S.overlayVisible then
        S.overlayVisible = viewNow
        if viewNow then S.stateDirty = true end
    end
    -- resolve game objects
    if not (validObj(S.pc) and validObj(S.pawn) and validObj(S.eq) and validObj(S.locker)) then
        local pc, pawn = acquirePlayer()
        local wasReady = S.ready
        S.ready = false
        -- A new community/save may be loading.  Never carry the previous
        -- community's scope into the new one.
        S.communityKey, S.communityName, S.communityStoreFile = nil, "", nil
        S.skinBindingsLoaded = false
        S.skinBindings, S.skinRecords = {}, {}
        S.lastSkinTrack, S.lastLockerTrack, S.lastSkinInitTry = 0, 0, 0
        if pc and pawn then
            local eq
            pcall(function() eq = pawn.EquipmentComponent end)
            if validObj(eq) then
                S.pc, S.pawn, S.eq = pc, pawn, eq
                S.locker = acquireLocker(pc)
                if validObj(S.locker) then
                    S.ready = true
                    if not wasReady then S.stateDirty = true end
                    if not S.catalog then S.catalog = buildCatalog() end
                    if not S.catalog then S.ready = false end
                end
            end
        end
        if wasReady ~= S.ready then S.stateDirty = true end
    end
    resolveComponents()
    if S.ready then
        if not S.readySince then S.readySince = os.clock() end
    else
        S.readySince = nil
    end
    local initSettled = S.readySince and ((os.clock() - S.readySince) >= SKIN_INIT_DELAY)
    if S.ready and not S.skinBindingsLoaded and initSettled then
        local nowInit = os.clock()
        if (nowInit - (S.lastSkinInitTry or 0)) >= 0.4 then
            S.lastSkinInitTry = nowInit
            local okB, resB = pcall(initSkinBindings, ((nowInit - (S.readySince or nowInit)) >= 5.0))
            if not okB then
                log("skin binding init failed", tostring(resB))
                S.skinBindingsLoaded = true
                S.skinBindings, S.skinRecords = {}, {}
            end
        end
    end
    -- Component/material calls must run in the game thread. On UE4SS 4.0+ the
    -- whole tick already runs there. On older builds fall back to
    -- ExecuteInGameThread, which does not allow synchronous results.
    -- Start replaying as soon as the save is READY.  applySkinToComponent
    -- verifies every material/texture assignment and the replay loop retries;
    -- the snow texture itself is normally loaded within about two seconds.
    local settled = S.readySince and ((os.clock() - S.readySince) >= SKIN_REPLAY_DELAY)
    if S.ready and S.skinBindingsLoaded then
        local okT, errT = pcall(trackSkinBindings)
        if not okT then log("skin tracking error", tostring(errT)) end
    end
    if GAME_THREAD_LOOP then
        if settled then ensureCustomizations(false) end
    elseif settled and (#S.skinRecords > 0) then
        queueReapply()
    end

    -- consume at most one command per tick
    local f = io.open(cmdPath, "r")
    if f then
        local line = f:read("*l")
        f:close()
        os.remove(cmdPath)
        if line and #line > 0 then
            if GAME_THREAD_LOOP then
                local ok, err = pcall(processCommand, line)
                if not ok then log("command error", tostring(err)); notice("ERR_FAILED", "-") end
            else
                -- Run the command in the game thread so attachment and skin
                -- material calls are safe.
                ExecuteInGameThread(function()
                    local ok, err = pcall(processCommand, line)
                    if not ok then log("command error", tostring(err)); notice("ERR_FAILED", "-") end
                end)
            end
        end
    end
    publish()
end

S.skinStore = loadMap(skinStorePath)
-- The fire-mode modification option was removed in v2.2.2. Delete any legacy
-- record so an old install cannot keep reapplying modes behind the user's back.
do
    local legacy = io.open(legacyFireStorePath, "r")
    if legacy then
        legacy:close()
        os.remove(legacyFireStorePath)
        log("removed legacy fire-mode store", legacyFireStorePath)
    end
end
log("backend v" .. VERSION .. " starting from", root, "legacySkins", #sortedKeys(S.skinStore), "loop", GAME_THREAD_LOOP and "game" or "async")
do
    local vf = io.open(viewPath, "w")
    if vf then vf:write("0"); vf:close() end
end
launchOverlay(false)
local loopFn = GAME_THREAD_LOOP and LoopInGameThreadWithDelay or LoopAsync
loopFn(140, function()
    local ok, err = pcall(tick)
    if not ok then log("tick error", tostring(err)) end
    return false
end)
