using System;

namespace Nordschleife
{
    /// <summary>
    /// A nordschleife_track.json szerkezete.
    /// A JsonUtility csak egyszerű mezőket és egydimenziós tömböket olvas, ezért a
    /// pontok lapos tömbben vannak: [x, y, z, w, szakasz_index] * count (stride = 5).
    ///   x = kelet (m), y = észak (m), z = magasság (m), w = szélesség (m)
    /// Unity-ben: X = x, Y = z, Z = y.
    /// </summary>
    [Serializable]
    public class TrackData
    {
        public string name;
        public string source;
        public int stride;
        public int count;
        public float length;
        public bool closed;
        public bool clockwise;
        public TrackSection[] sections;
        public float[] points;
    }

    [Serializable]
    public class TrackSection
    {
        public string name;
        public int start;   // az első pont indexe (zárt körnél átfordulhat a 0. pontra)
        public int count;   // a szakasz pontjainak száma
    }
}
