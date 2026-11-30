using System.IO;
using System.Text;
using UnityEngine;

internal static class ReviewImage
{
    public static void Save(string path, Color32[] pixels, int width, int height)
    {
        var rgb = new byte[width * height * 3];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color32 pixel = pixels[(height - 1 - y) * width + x];
                int offset = (y * width + x) * 3;
                rgb[offset] = pixel.r;
                rgb[offset + 1] = pixel.g;
                rgb[offset + 2] = pixel.b;
            }
        using (var stream = new BinaryWriter(File.Create(path)))
        {
            stream.Write(Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n"));
            stream.Write(rgb);
        }
    }
}
