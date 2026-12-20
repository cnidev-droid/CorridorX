using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CorridorX
{
    public class WolfMap
    {
        public string Name { get; set; } = string.Empty;
        public int Width { get; set; }
        public int Height { get; set; }
        public ushort[,] Walls { get; set; } = new ushort[0, 0];
        public ushort[,] Objects { get; set; } = new ushort[0, 0];
    }
    public static class WolfMapLoader
    {
        public static List<WolfMap> LoadAllMaps(string mapHeadPath, string mapTempPath)
        {
            var maps = new List<WolfMap>();

            byte[] headBytes = File.ReadAllBytes(mapHeadPath);
            ushort rlewTag = BitConverter.ToUInt16(headBytes, 0);

            using (var fs = new FileStream(mapTempPath, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs))
            {
                for (int i = 2; i + 4 <= headBytes.Length; i += 4)
                {
                    int headerOffset = BitConverter.ToInt32(headBytes, i);
                    if (headerOffset <= 0 || headerOffset >= fs.Length)
                        continue;

                    fs.Seek(headerOffset, SeekOrigin.Begin);

                    // 38-byte Level Header
                    uint[] planeStarts = new uint[] { br.ReadUInt32(), br.ReadUInt32(), br.ReadUInt32() };
                    ushort[] planeLengths = new ushort[] { br.ReadUInt16(), br.ReadUInt16(), br.ReadUInt16() };
                    ushort width = br.ReadUInt16();
                    ushort height = br.ReadUInt16();
                    byte[] nameBytes = br.ReadBytes(16);
                    string name = Encoding.ASCII.GetString(nameBytes).TrimEnd('\0');

                    // I v1.0 (MAPTEMP.WL1) are the planes only RLEW-compressed
                    ushort[] plane0 = ReadAndDecompressPlane(fs, br, planeStarts[0], planeLengths[0], rlewTag);
                    ushort[] plane1 = ReadAndDecompressPlane(fs, br, planeStarts[1], planeLengths[1], rlewTag);

                    var map = new WolfMap
                    {
                        Name = name,
                        Width = width,
                        Height = height,
                        Walls = To2DGrid(plane0, width, height),
                        Objects = To2DGrid(plane1, width, height)
                    };

                    maps.Add(map);
                }
            }

            return maps;
        }

        private static ushort[] ReadAndDecompressPlane(FileStream fs, BinaryReader br, uint offset, ushort length, ushort rlewTag)
        {
            fs.Seek(offset, SeekOrigin.Begin);
            byte[] compressed = br.ReadBytes(length);
            return RlewExpand(compressed, rlewTag);
        }

        private static ushort[] RlewExpand(byte[] source, ushort rlewTag)
        {
            ushort finalByteLength = BitConverter.ToUInt16(source, 0);
            ushort[] dest = new ushort[finalByteLength / 2];

            int srcPos = 2;
            int dstPos = 0;

            while (dstPos < dest.Length && srcPos + 1 < source.Length)
            {
                ushort value = BitConverter.ToUInt16(source, srcPos);
                srcPos += 2;

                if (value == rlewTag)
                {
                    ushort count = BitConverter.ToUInt16(source, srcPos);
                    ushort repeatedValue = BitConverter.ToUInt16(source, srcPos + 2);
                    srcPos += 4;

                    for (int i = 0; i < count && dstPos < dest.Length; i++)
                    {
                        dest[dstPos++] = repeatedValue;
                    }
                }
                else
                {
                    dest[dstPos++] = value;
                }
            }

            return dest;
        }

        private static ushort[,] To2DGrid(ushort[] flat, int width, int height)
        {
            var grid = new ushort[width, height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    grid[x, y] = flat[y * width + x];
                }
            }
            return grid;
        }
    }
}
