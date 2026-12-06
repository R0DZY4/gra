// Punkt lub wektor na płaszczyźnie mapy, w metrach.
// X to oś wschód–zachód, Y to oś północ–południe (w Unity odpowiada jej oś Z).
// Symulacja nie używa typów Unity, dlatego ma własny, prosty wektor.
using System;

namespace Osada.Simulation.Core
{
    public readonly struct Vec2
    {
        public readonly float X;
        public readonly float Y;

        public Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        public float Length => MathF.Sqrt(X * X + Y * Y);

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Y + b.Y);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Y - b.Y);
        public static Vec2 operator *(Vec2 a, float k) => new Vec2(a.X * k, a.Y * k);

        public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;

        public override string ToString() => $"({X:0.#}, {Y:0.#})";
    }
}
