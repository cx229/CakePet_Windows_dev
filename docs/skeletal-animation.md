# Skeletal animation

Skeletal animation is a separate animation type in the Windows material editor. It does not use GIF or image frame resources. Choose **骨骼动画** when creating an animation to open the dedicated skeleton editor. The editor previews the animation, lets you choose or import a rig, arrange pose keyframes, and edit a joint's 3D coordinates.

A mode stores its skeleton resource and pose keyframes:

```json
{
  "type": "skeletal",
  "rig": "skeletal/white-cat.cp3d.json",
  "loopMode": "infinite",
  "keyframes": [
    { "pose": "walk-a", "delay": 180 },
    { "pose": "walk-b", "delay": 180 }
  ]
}
```

The starter package includes four usable examples: **骨骼待机**, **骨骼行走**, **骨骼坐下**, and **骨骼小跳**. The first three loop; the hop is a one-shot animation. They are grouped under **骨骼动画**.

Rig assets use the `*.cp3d.json` extension. A rig contains base 3D joints, capsule bones, and named poses. Each pose can override any subset of joints with absolute coordinates. Joint coordinates and bone radii use relative 3D units. Optional bone depth controls draw order, and optional pose yaw rotates the full pose.

GIF and image-frame animations keep their existing editor and playback path.
