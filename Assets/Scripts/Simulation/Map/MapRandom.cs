// Generator liczb losowych z ziarna (algorytm mulberry32, ten sam co w szkicu krajobraz-v6.html).
// To samo ziarno zawsze daje ten sam ciąg liczb, dlatego mapę da się odtworzyć.
namespace Osada.Simulation.Map
{
    public sealed class MapRandom
    {
        uint state;

        public MapRandom(uint seed)
        {
            state = seed;
        }

        public uint NextUInt()
        {
            unchecked
            {
                state += 0x6D2B79F5u;
                uint t = state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return t ^ (t >> 14);
            }
        }

        // Liczba z przedziału [0, 1).
        public float NextFloat() => (NextUInt() >> 8) / 16777216f;

        public float Range(float min, float max) => min + (max - min) * NextFloat();

        // Liczba całkowita z przedziału [0, max).
        public int Next(int max) => (int)(NextFloat() * max);
    }
}
