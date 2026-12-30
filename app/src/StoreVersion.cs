using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace SpotifyLyrics
{
    /// <summary>
    /// The Microsoft Store version of Spotify, once patched, only starts through
    /// "spicetify auto". It gets a shortcut for that, on the desktop and in the Start menu.
    /// </summary>
    internal static class StoreVersion
    {
        public static void CreateShortcuts(Host host, Spicetify spicetify, string package, string name, Action<string> log)
        {
            var icon = MakeIcon(package, spicetify.ConfigDir, log);
            foreach (var folder in new[] { host.Desktop, host.StartMenu })
            {
                var old = Path.Combine(folder, "Spotify (Lyrics Color).lnk"); // Lyrics Color 1.1.0 and older
                if (File.Exists(old)) File.Delete(old);
                Shortcut.Create(Path.Combine(folder, name), spicetify.Exe, "auto", "Start Spotify with Spicetify extensions", icon, minimized: true);
            }
            log("Created the shortcut \"Spotify (Spicetify)\"");
        }

        // The Store folder changes with every Spotify update, so its logo is packed into an
        // .ico next to the Spicetify config. In the logo the circle touches the edges and
        // looks cut on a shortcut, so each size is drawn a little smaller, except the
        // smallest ones, which are drawn by hand for their size. The name of the file has a
        // fingerprint of its content, because Windows remembers icons by path.
        private static string MakeIcon(string package, string folder, Action<string> log)
        {
            try
            {
                string Logo(int size) => Path.Combine(package, "Assets", $"Square44x44Logo.targetsize-{size}_altform-unplated.png");
                var exe = Path.Combine(package, "Spotify.exe");
                if (!File.Exists(Logo(256))) return File.Exists(exe) ? exe + ",0" : null;
                var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 72, 96, 256 };
                byte[][] images;
                using (var source = Image.FromFile(Logo(256)))
                    images = sizes.Select(size => size <= 24 && File.Exists(Logo(size)) ? File.ReadAllBytes(Logo(size)) : Draw(source, size)).ToArray();

                var stream = new MemoryStream();
                var writer = new BinaryWriter(stream);
                writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)images.Length);
                var offset = 6 + 16 * images.Length;
                for (var i = 0; i < images.Length; i++)
                {
                    var side = (byte)(sizes[i] >= 256 ? 0 : sizes[i]); // 0 means 256
                    writer.Write(side); writer.Write(side); writer.Write((ushort)0);
                    writer.Write((ushort)1); writer.Write((ushort)32);
                    writer.Write((uint)images[i].Length); writer.Write((uint)offset);
                    offset += images[i].Length;
                }
                foreach (var image in images) writer.Write(image);
                writer.Flush();
                var bytes = stream.ToArray();
                string fingerprint;
                using (var sha = SHA256.Create()) fingerprint = string.Concat(sha.ComputeHash(bytes).Take(4).Select(b => b.ToString("x2")));
                var path = Path.Combine(folder, $"spotify-lyrics-icon-{fingerprint}.ico");
                foreach (var old in Directory.GetFiles(folder, "spotify-lyrics-icon*.ico").Where(f => f != path)) File.Delete(old);
                File.WriteAllBytes(path, bytes);
                return path + ",0";
            }
            catch (Exception e)
            {
                log("Could not make the icon of the shortcut: " + e.Message);
                return null;
            }
        }

        private static byte[] Draw(Image source, int size)
        {
            var margin = Math.Max(1, (int)Math.Round(size * 0.06));
            using (var bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var png = new MemoryStream())
            {
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.DrawImage(source, margin, margin, size - 2 * margin, size - 2 * margin);
                bitmap.Save(png, ImageFormat.Png);
                return png.ToArray();
            }
        }
    }
}
