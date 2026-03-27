🎮 What is the Game

Genre:
Casual PvP / Territory Builder / Arcade

Description:
The player controls a character that collects resources with a tail, automatically expands their territory, and competes with other players for map control through a frontline (wall) system.

Core Idea:
Collect → Grow → Push → Take Risks

References:

Paper.io (tail, eliminations)
Slither.io (movement + risk)
Territory control games
Light Clash-like pressure (resource-driven)
🎮 Controls

Mobile (basic):

Movement — swipe
Character moves continuously
Tail automatically follows the player

Additional:

Territory growth direction selection:
buttons / UI (↑ ↓ ← →)
🔁 Core Mechanics
1. Resource Collection
Player moves around the map
Tail collects resources on contact
Resources are granted instantly
2. Territory Growth
Territory expands automatically
Growth depends on collected resources
Expansion spreads from borders

Player controls:

growth direction or priority
3. Risk / Safety
Inside own territory → safe
Outside territory → vulnerable
4. Combat System (PvP)

Elimination:

Tail touches enemy or enemy tail → enemy dies

Respawn:

Player returns to base
5. Territory Collision

When territories touch:

→ a wall (frontline) appears

6. Wall Pressure System
Each player has attack power (charge)
Charge is accumulated from resources

Logic:

If both players have charge → the wall stays in place while both charges drain over time
If one side reaches zero → the wall slowly retreats toward that player
7. Reverse Pressure
If charge = 0 → wall retreats
8. Dash Ability
Player can activate an ability
Instantly pushes the wall forward
Consumes all charge
🧪 MVP (First Prototype)

The minimum playable version should include:

Player:
movement
tail
Resources:
resource spawning
collection via tail
Territory:
grid-based map
player starting area
auto-expansion from resources
Control:
growth direction selection
4 directions if base is centered
2 directions if base is in a corner
PvP:
tail-based elimination
respawn
Collisions:
simple wall between two territories
wall movement forward/backward
Attack:
basic charge system
charge affects wall movement

❗ Not required for MVP:

complex AI
balance
visual polish
advanced abilities
✅ Definition of Done

The prototype is considered “done” if:

Core Loop Works:
player can leave territory → collect resources → expand territory
Territory Growth:
territory expands based on resources
growth feels deterministic (not random)
PvP:
players can eliminate each other via tail
respawn works
Collision:
wall appears when territories meet
wall moves depending on strength
Control:
player can influence growth direction
Gameplay:
there is risk outside territory
farming has value
there is a sense of pressure
Minimum “Fun Check”:
player understands what to do without explanation
there is a choice: farm or attack
there is a sense of progression
🚀 Summary

If the player:

moves
collects
grows
fights for territory

and it feels clear and engaging —
👉 the MVP is successful