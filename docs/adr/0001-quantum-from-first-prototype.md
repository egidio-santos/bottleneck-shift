# Photon Quantum 3 from the first prototype

Online co-op at launch is a hard requirement, and workers fighting over the same part or station is the case deterministic rollback handles best. All gameplay therefore lives in Quantum's ECS from the first prototype, run in Quantum Local Mode for couch play, with Unity 6 as the view layer only. A plain-Unity prototype would test the fun sooner, but moving it into Quantum ECS later would be a rewrite.

## Considered Options

- **Plain Unity prototype first, netcode later:** rejected because the port into Quantum's ECS and `FP` math replaces all gameplay code.
- **Godot 4.6:** rejected because Quantum is Unity-only, Photon Fusion for Godot is a preview with no console target, and Xbox builds need a third party such as W4 Games.
- **Photon Fusion on Unity:** rejected because Quantum's predict-and-rollback gives every player instant pickups with input-only bandwidth.
