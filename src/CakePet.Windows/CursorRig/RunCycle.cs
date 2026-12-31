// Adapted from brocketdesign/cat-cursor, Windows sources, commit 320436985a25f86e9e4518ab54f4dce4d7f83117.
// https://github.com/brocketdesign/cat-cursor/tree/320436985a25f86e9e4518ab54f4dce4d7f83117/windows
using System.Runtime.InteropServices;
using System.Text.Json;
using static CakePet.Windows.CursorRig.M;

namespace CakePet.Windows.CursorRig;

/// Joint positions in cat space: x forward, y left, z up. Plain floats only, so the springs can walk over the memory.
[StructLayout(LayoutKind.Sequential)]
struct Pose
{
    public V3 hip, chest, head, fl, fr, hl, hr, tailBase;
    public float headYaw, headPitch, headRoll, earBack, tailUp, tailCurl, tailSide, tailSideCurl, rollX, rollY, lift, hipR, chestR, eyeOpen, mouth, tuck, squash, tailWave;

    public static readonly Pose Rest = new Pose {
        hip = new V3(-17, 0, 33), chest = new V3(11, 0, 34), head = new V3(23, 0, 58), fl = new V3(13, 7, 5), fr = new V3(13, -7, 5), hl = new V3(-20, 7.5f, 5), hr = new V3(-20, -7.5f, 5), tailBase = new V3(-11, 0, 7),
        headPitch = 0.24f, tailUp = 0.98f, tailCurl = 0.135f, hipR = 14.5f, chestR = 13.5f, eyeOpen = 1, tailWave = 0.1f };
    static V3 All(float x) => new V3(x, x, x);
    /// How fast each joint follows its target, and how much it swings past (1 = not at all). Loose parts swing most.
    static readonly Pose Speed = new Pose {
        hip = All(1), chest = All(1), head = All(0.82f), fl = All(1.5f), fr = All(1.5f), hl = All(1.5f), hr = All(1.5f), tailBase = All(1),
        headYaw = 0.8f, headPitch = 0.8f, headRoll = 0.7f, earBack = 0.95f, tailUp = 0.55f, tailCurl = 0.42f, tailSide = 0.5f, tailSideCurl = 0.4f,
        rollX = 0.8f, rollY = 0.8f, lift = 1, hipR = 1, chestR = 1, eyeOpen = 2, mouth = 1.4f, tuck = 1.2f, squash = 0.9f, tailWave = 0.6f };
    static readonly Pose Calm = new Pose {
        hip = All(0.68f), chest = All(0.68f), head = All(0.55f), fl = All(1), fr = All(1), hl = All(1), hr = All(1), tailBase = All(1),
        headYaw = 0.6f, headPitch = 0.5f, headRoll = 0.5f, earBack = 0.35f, tailUp = 0.75f, tailCurl = 0.7f, tailSide = 0.5f, tailSideCurl = 0.55f,
        rollX = 0.8f, rollY = 1, lift = 0.8f, hipR = 0.6f, chestR = 0.6f, eyeOpen = 1, mouth = 0.7f, tuck = 1, squash = 0.34f, tailWave = 1 };

    /// Moves `a` towards `goal` as if every joint hung on a spring.
    public static unsafe void Spring(ref Pose a, ref Pose v, Pose goal, float rate, float dt)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(dt * 240)); float h = dt / steps;
        Pose speed = Speed, calm = Calm;
        fixed (Pose* pa = &a, pv = &v)
        {
            float* x = (float*)pa, u = (float*)pv, g = (float*)&goal, s = (float*)&speed, c = (float*)&calm;
            for (int i = 0; i < sizeof(Pose) / 4; i++)
            {
                float w = rate * s[i];
                for (int n = 0; n < steps; n++) { u[i] = (u[i] + w * w * h * (g[i] - x[i])) / (1 + 2 * c[i] * w * h); x[i] += u[i] * h; }
            }
        }
    }
}

internal static class RunCycle
{
    // Bake joint positions only. Both editor and resident host sample by pose,
    // so seeking or switching facing never advances another pet's simulation.
    private const int Count = 16;
    private static readonly Pose[] Cycle = Sample();

    private static Pose[] Sample()
    {
        var frames = new Pose[Count];
        Pose current = Pose.Rest, motion = default;
        const int substeps = 3;
        for (int step = 0; step < Count * substeps * 5; step++)
        {
            float phase = (step % (Count * substeps)) / (float)(Count * substeps);
            Pose goal = Pose.Rest;
            Run(ref goal, phase);
            Pose.Spring(ref current, ref motion, goal, 34, 0.025f / substeps);
            if (step % substeps == 0) frames[step / substeps % Count] = current;
        }
        return frames;
    }

    private static void Run(ref Pose p, float phase) {
        float w = phase * 2 * PI, s = sin(w), c = cos(w);
        p.hip = new V3(-18 - s * 4, 0, 29 + c * 4); p.chest = new V3(12 + s * 4, 0, 30 - c * 3); p.head = new V3(27 + s * 3, 0, 50 - c * 2.5f);
        p.lift = max(0, s) * 7;
        p.fl = new V3(14 + s * 20, 6, 5 + max(0, c) * 9); p.fr = new V3(14 + sin(w - 0.5f) * 20, -6, 5 + max(0, cos(w - 0.5f)) * 9);
        p.hl = new V3(-17 - s * 19, 6.5f, 5 + max(0, -c) * 7); p.hr = new V3(-17 - sin(w - 0.4f) * 19, -6.5f, 5 + max(0, -cos(w - 0.4f)) * 7);
        p.squash = s * 0.05f; p.tailUp = 0.6f + c * 0.2f; p.tailCurl = 0.07f + s * 0.05f; p.tailWave = 0.16f; p.earBack = 0.35f; p.hipR = 13.5f; p.chestR = 12.5f;
    }

    public static byte[] Render(JsonElement key, int side, int facing)
    {
        int index = key.TryGetProperty("stride", out var frame) && frame.TryGetInt32(out var i)
            ? Math.Clamp(i, 0, Count - 1) : 0;
        var pose = Cycle[index];
        foreach (var item in key.GetProperty("joints").EnumerateObject())
        {
            var v = item.Value;
            var q = new V3(v[0].GetSingle(), v[1].GetSingle(), v[2].GetSingle());
            switch (item.Name)
            {
                case "hip": pose.hip = q; break;
                case "chest": pose.chest = q; break;
                case "head": pose.head = q; break;
                case "fl": pose.fl = q; break;
                case "fr": pose.fr = q; break;
                case "hl": pose.hl = q; break;
                case "hr": pose.hr = q; break;
                case "tailBase": pose.tailBase = q; break;
            }
        }
        float heading = facing < 0 ? -PI + .54f : -.54f;
        var rig = Rig.Build(pose, heading, index * (2 * PI / (3.2f * Count)));
        // Fixed ground and camera across all phases, with extra room behind the hips.
        return Renderer.Shared.Draw(rig, side, side / 142f, 120 - 71 - 13 * facing, 41);
    }
}
