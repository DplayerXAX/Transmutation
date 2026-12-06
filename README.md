# Transmutation

A Unity first-person game project with creature interactions, traversal, ecology, combat experiments, procedural terrain, and a reflection/journal space.

- [Project context](Docs/PROJECT_CONTEXT.md): project and technical orientation; consult when needed.
- [AGENTS.md](AGENTS.md): short working rules for AI contributors.
- [Design guide](Docs/DESIGN_GUIDE.md): draft for the project owner to edit; consult for design decisions.
- [Systems index](Assets/Scripts/README.md): find the relevant local README.
- [Creature index](Assets/Scripts/Creatures/README.md): shared creature contract and feature guides.

Open this repository root through Unity Hub using the version in [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt). The configured entry scene is `Assets/Scenes/Scene_MainMenu.unity`; use the relevant local guide for a particular prototype.

**Every creature has a prefab.** Each `Creature` lives in a prefab under `Assets/Prefabs/Creatures/` with its model (meshes and materials saved as assets) visible in Edit mode. Scenes place prefab instances, and code that spawns creatures at runtime instantiates those prefabs. Don't build a creature from scratch with `AddComponent` at Play, and don't stand in for one with a scene marker that becomes a creature only at Play. Runtime code may animate or add to the model, but not replace it.

Local READMEs are the preferred documentation for current behavior. Keep them accurate when changing a feature, and create a concise guide if it has none.
