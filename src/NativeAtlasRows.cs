using UnityEngine;

namespace RoadStyleIntoKorea {
    internal static class NativeAtlasRows {
        // Both readbacks are RGBA32. These views belong to the textures and
        // must not survive a yield, Apply, or destruction of either texture.
        internal static int WriteSlice(Texture2D atlas, Texture2D tile, int width, int tileWidth,
            int firstColumn, int[] columns, int[] rows, int row) {
            var timer = FrameTimer.StartNew();
            var pixels = atlas.GetPixelData<Color32>(0);
            var pattern = tile.GetPixelData<Color32>(0);
            do {
                int offset = row * width, patternRow = rows[row] * tileWidth;
                for (int x = firstColumn; x < width; x++) {
                    var color = pattern[patternRow + columns[x]];
                    color.a = pixels[offset + x].a;
                    pixels[offset + x] = color;
                }
                row++;
            } while (row < rows.Length && timer.Milliseconds < 1);
            return row;
        }
    }
}
