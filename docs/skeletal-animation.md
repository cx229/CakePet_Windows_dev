# 3D skeletal animation assets

Windows DEV accepts a `*.cp3d.json` rig as a frame resource. A rig contains named 3D joints, capsule bones, and named poses. Each animation frame selects one pose with its `pose` field. The ordinary animation cursor controls frame duration, looping, chaining, function selection, and interruption, so GIF and image frames continue to use their existing path.

The editor's frame dialog can import a rig and choose its pose. A rig can also be copied into a package's `skeletal/` folder and referenced by a frame:

```json
{
  "res": "skeletal/white-cat.cp3d.json",
  "pose": "walk-a",
  "delay": 100
}
```

Required asset shape:

```json
{
  "format": "cakepet.skeletal/1",
  "focalLength": 3.4,
  "scale": 0.43,
  "yaw": 0.08,
  "joints": { "body": [0, 0, 0], "head": [0.5, 0.2, 0] },
  "bones": [
    { "from": "body", "to": "head", "radius": 0.2, "color": [248, 248, 252] }
  ],
  "poses": {
    "idle": { "joints": {} },
    "step": { "joints": { "head": [0.5, 0.24, 0] } }
  }
}
```

Joint coordinates and radii are relative 3D units. Each pose overrides any subset of the base joints with absolute coordinates. Bone depth controls draw order; optional pose `yaw` rotates the full pose. `assets/default/skeletal/white-cat.cp3d.json` is a starter rig with `idle`, `walk-a`, and `walk-b` poses.
