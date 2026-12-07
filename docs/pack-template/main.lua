-- My Pack: a starting point. Copy this folder to <mods>/<YourMod>/moonscript/my-pack/ and change the id in pack.json.
-- Everything you want to keep across a save goes in the global table `state` (plain data only; ask for "pack.save").
-- Run /packs my-pack in the Shift+Y console to see what the pack costs and why it stopped, if it did.

state = state or { days = 0 }

on("day", function(ev)                 -- needs the "events" permission
  state.days = state.days + 1
end)

command("hello", function(args)        -- needs the "commands" permission: /hello [text]
  print("Hello from my pack. Days seen: " .. state.days)
  if args ~= "" then print("You said: " .. args) end
end)
