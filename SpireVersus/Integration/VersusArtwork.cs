using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace SpireVersus.Integration
{
    internal enum VersusArt { Multiplayer, StandardRace, BlitzRace, StandardPvp, BlitzPvp, ProgressiveDuel }

    internal static class VersusArtwork
    {
        private static readonly Dictionary<VersusArt, Texture2D> textures = new();
        internal static string ResourcePath(VersusArt slot) => $"SpireVersus.Artwork.{slot}.png";

        internal static void Apply(NSubmenuPortrait portrait, VersusArt slot)
        {
            if (!textures.TryGetValue(slot, out var texture))
            {
                string name = ResourcePath(slot);
                using var source = typeof(VersusArtwork).Assembly.GetManifestResourceStream(name)
                    ?? throw new FileNotFoundException("Missing Versus portrait", name);
                using var data = new MemoryStream();
                source.CopyTo(data);
                using var image = new Image();
                if (image.LoadPngFromBuffer(data.ToArray()) != Error.Ok)
                    throw new InvalidDataException(name);
                // Double native portrait resolution for larger configuration previews.
                image.Resize(756, 576, Image.Interpolation.Lanczos);
                textures[slot] = texture = ImageTexture.CreateFromImage(image);
            }
            portrait.Texture = texture;
        }
    }
}
