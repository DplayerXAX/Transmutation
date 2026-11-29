# Echo Sight (回声视野)

A device for exploring underground: press **V** to switch it on. Within `radius` of the player's eye, terrain,
buildings and other shapes are drawn as glowing outlines on black. A pulse sweeps outward every few seconds, and
creatures in range glow warm, even through walls (dimmer there). Up close (`nearRadius`) some real colour is kept.

| File | Role |
| --- | --- |
| `EchoSight.cs` | The device. Adds itself to every `SmoothFirstPersonController` at scene load (`EchoSight.AutoAttach = false` stops that). Toggle key, range, pulse, creature options. `SetOn`, `Toggle`, `Ping` for gameplay code. |
| `EchoSightFeature.cs` | URP Render Graph feature, enabled on `PC_Renderer` and `Mobile_Renderer`. Only runs while the device is on or fading out. |
| `EchoSight.shader` / `.mat` | Pass 0: full-screen outline composite. Pass 1: creature glow. Look settings (colours, line thickness and sensitivity, pulse width) are on the material. |

Gating it behind gameplay (find or craft it first): set `keyEnabled = false` and call `SetOn(true)` from that code.

Creatures come from `CreatureRegistry` (every `Creature`, including non-living hand items such as the baton).
