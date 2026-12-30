using System;
using System.Collections.Generic;
using System.Linq;

namespace SpotifyLyrics
{
    /// <summary>One extension of the family and where it comes from.</summary>
    public sealed class Extension
    {
        public string Id;
        public string Name;
        public string File;
        public string Slug;
        public string Repo;
        /// <summary>Ticked when nothing is installed yet. The others are extras.</summary>
        public bool Recommended;
    }

    public static class Catalog
    {
        // In the order of the window: Lyrics Study is the main one.
        public static readonly IReadOnlyList<Extension> All = new[]
        {
            new Extension { Id = "lyricsStudy", Name = "Lyrics Study", File = "lyricsStudy.js", Slug = "lyrics-study", Repo = "LCP4CH3C0/spotify-lyrics-study", Recommended = true },
            new Extension { Id = "lyricsColor", Name = "Lyrics Color", File = "lyricsColor.js", Slug = "lyrics-color", Repo = "LCP4CH3C0/spotify-lyrics-color", Recommended = true },
            new Extension { Id = "audioVisualizer", Name = "Audio Visualizer", File = "audioVisualizer.js", Slug = "audio-visualizer", Repo = "LCP4CH3C0/spotify-lyrics-audiovisualizer" },
        };

        public static Extension Find(string id) =>
            All.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
    }
}
