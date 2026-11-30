# Echo Sight (回声视野)

Sight for exploring underground, given by the **Echo Bat** (`Scripts/Creatures/EchoBat.cs`): carry it like the Rewind
Coil (one lies beside each) and use it (LMB): it screeches, one **scan**. A wave runs out from the player's eye at
`scanSpeed` (40 m/s) to `radius` (60 m); terrain, buildings and other shapes it touches are drawn as glowing outlines
on black, and creatures glow warm, even through walls (dimmer there). Each spot fades back to the normal view
`scanHold` (4 s) after the wave passed it; the rest of the view is never darkened.

Continuous mode (`SetOn` / `Activate(seconds)`, or the debug key V with `keyEnabled`) is the older always-on version: the
whole view within `radius` turns to outlines and a pulse sweeps out every few seconds. Up close (`nearRadius`) some real
colour is kept.

| File | Role |
| --- | --- |
| `EchoSight.cs` | The sight on the player. Adds itself to every `SmoothFirstPersonController` at scene load (`EchoSight.AutoAttach = false` stops that). `Scan()` (the bat), `Activate(seconds)`, `SetOn`, `Toggle`, `Ping`. Range, pulse and creature options. Debug key V only with `keyEnabled`. The creature the player holds is not outlined. |
| `EchoSightFeature.cs` | URP Render Graph feature, enabled on `PC_Renderer` and `Mobile_Renderer`. Only runs while a scan or the continuous sight is showing. |
| `EchoSight.shader` / `.mat` | Pass 0: full-screen outline composite. Pass 1: creature glow. Look settings (colours, line thickness and sensitivity, pulse width) are on the material. |

Besides the terrain's own line art (brightened in range), smooth cave walls get level lines and rings round the player
so their shape reads even where no edge is found.

Creatures come from `CreatureRegistry` (every `Creature`, including non-living hand items such as the baton).
