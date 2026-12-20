using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Media;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CorridorX
{
    public static class VSwapLoader
    {
        public const int TextureSize = 64;

        public static List<int[]> LoadWallTextures(string vswapPath)
        {
            uint[] palette = BuildWolfPalette();
            var textures = new List<int[]>();

            using (var fs = new FileStream(vswapPath, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs))
            {
                ushort numChunks = br.ReadUInt16();
                ushort spriteStart = br.ReadUInt16();
                ushort soundStart = br.ReadUInt16();

                uint[] chunkOffsets = new uint[numChunks];
                for (int i = 0; i < numChunks; i++)
                    chunkOffsets[i] = br.ReadUInt32();

                ushort[] chunkLengths = new ushort[numChunks];
                for (int i = 0; i < numChunks; i++)
                    chunkLengths[i] = br.ReadUInt16();

                // Read all walls (index 0 to spriteStart - 1)
                for (int i = 0; i < spriteStart; i++)
                {
                    int[] pixels = new int[TextureSize * TextureSize];

                    if (chunkOffsets[i] > 0 && chunkLengths[i] >= TextureSize * TextureSize)
                    {
                        fs.Seek(chunkOffsets[i], SeekOrigin.Begin);
                        byte[] rawIndices = br.ReadBytes(TextureSize * TextureSize);

                        // Maintain the column-major order (texX * 64 + texY) for fast raycasting
                        for (int p = 0; p < rawIndices.Length; p++)
                        {
                            pixels[p] = unchecked((int)palette[rawIndices[p]]);
                        }
                    }

                    textures.Add(pixels);
                }
            }

            return textures;
        }

        private static uint[] BuildWolfPalette()
        {
            byte[] vga6Bit = new byte[]
            {
            0,0,0, 0,0,42, 0,42,0, 0,42,42, 42,0,0, 42,0,42, 42,21,0, 42,42,42,
            21,21,21, 21,21,63, 21,63,21, 21,63,63, 63,21,21, 63,21,63, 63,63,21, 63,63,63,
            // Gray scale (16-31)
            59,59,59, 55,55,55, 52,52,52, 48,48,48, 45,45,45, 42,42,42, 38,38,38, 35,35,35,
            31,31,31, 28,28,28, 25,25,25, 21,21,21, 18,18,18, 14,14,14, 11,11,11, 7,7,7,
            // Red tones (32-47)
            63,0,0, 59,0,0, 55,0,0, 52,0,0, 48,0,0, 45,0,0, 42,0,0, 38,0,0,
            35,0,0, 31,0,0, 28,0,0, 25,0,0, 21,0,0, 18,0,0, 14,0,0, 11,0,0,
            // Skin/brown/yellow tones (48-79)
            63,55,44, 63,52,38, 63,48,31, 63,44,25, 63,40,18, 63,36,12, 63,32,6, 63,28,0,
            59,25,0, 55,23,0, 52,21,0, 48,19,0, 44,17,0, 40,15,0, 36,13,0, 32,11,0,
            63,63,44, 63,63,35, 63,63,25, 63,63,16, 63,63,6, 59,59,0, 54,54,0, 49,49,0,
            44,44,0, 39,39,0, 34,34,0, 29,29,0, 24,24,0, 19,19,0, 14,14,0, 10,10,0,
            // Green tones (80-111)
            44,63,44, 35,63,35, 25,63,25, 16,63,16, 6,63,6, 0,59,0, 0,54,0, 0,49,0,
            0,44,0, 0,39,0, 0,34,0, 0,29,0, 0,24,0, 0,19,0, 0,14,0, 0,10,0,
            36,52,36, 31,48,31, 27,44,27, 23,40,23, 19,36,19, 15,32,15, 12,28,12, 9,24,9,
            6,20,6, 4,16,4, 2,13,2, 1,10,1, 0,8,0, 0,6,0, 0,4,0, 0,2,0,
            // Blue tones (112-159)
            44,44,63, 35,35,63, 25,25,63, 16,16,63, 6,6,63, 0,0,59, 0,0,54, 0,0,49,
            0,0,44, 0,0,39, 0,0,34, 0,0,29, 0,0,24, 0,0,19, 0,0,14, 0,0,10,
            44,54,63, 35,48,63, 25,42,63, 16,36,63, 6,30,63, 0,25,59, 0,22,54, 0,19,49,
            0,16,44, 0,14,39, 0,12,34, 0,10,29, 0,8,24, 0,6,19, 0,4,14, 0,2,10,
            28,36,44, 24,32,40, 20,28,36, 17,24,32, 14,20,28, 11,17,24, 8,14,20, 6,11,16,
            4,9,13, 3,7,10, 2,5,8, 1,4,6, 0,3,4, 0,2,3, 0,1,2, 0,0,1,
            // Purple & other shades (160-255)
            54,44,63, 48,35,63, 42,25,63, 36,16,63, 30,6,63, 25,0,59, 22,0,54, 19,0,49,
            16,0,44, 14,0,39, 12,0,34, 10,0,29, 8,0,24, 6,0,19, 4,0,14, 2,0,10,
            63,44,54, 63,35,48, 63,25,42, 63,16,36, 63,6,30, 59,0,25, 54,0,22, 49,0,19,
            44,0,16, 39,0,14, 34,0,12, 29,0,10, 24,0,8, 19,0,6, 14,0,4, 10,0,2,
            48,36,28, 44,32,24, 40,28,20, 36,24,17, 32,20,14, 28,17,11, 24,14,8, 20,11,6,
            16,9,4, 13,7,3, 10,5,2, 8,4,1, 6,3,0, 4,2,0, 3,1,0, 2,0,0,
            24,24,20, 21,21,17, 18,18,15, 15,15,12, 12,12,10, 10,10,8, 8,8,6, 6,6,4,
            5,5,3, 4,4,2, 3,3,2, 2,2,1, 2,2,1, 1,1,0, 1,1,0, 0,0,0,
            32,24,16, 28,20,13, 24,17,10, 20,14,8, 16,11,6, 12,8,4, 8,5,2, 4,2,1,
            0,42,42, 0,36,36, 0,30,30, 0,24,24, 0,18,18, 0,12,12, 0,6,6, 38,0,38,
            // Last 16 items (240-255)
            0,35,35, 0,28,28, 0,21,21, 0,14,14, 0,7,7, 25,25,38, 21,21,34, 18,18,30,
            14,14,26, 11,11,22, 8,8,18, 5,5,14, 3,3,10, 2,2,6, 1,1,3, 63,0,63
            };

            uint[] argb = new uint[256];
            int count = Math.Min(256, vga6Bit.Length / 3);

            for (int i = 0; i < count; i++)
            {
                uint r = (uint)((vga6Bit[i * 3] * 255) / 63);
                uint g = (uint)((vga6Bit[i * 3 + 1] * 255) / 63);
                uint b = (uint)((vga6Bit[i * 3 + 2] * 255) / 63);
                argb[i] = 0xFF000000u | (r << 16) | (g << 8) | b;
            }
            return argb;
        }

        public static class VSwapAtlasBuilder
        {
            public static WriteableBitmap CreateTextureGridBitmap(string vswapPath, int columns = 12, int padding = 2)
            {
                List<int[]> textures = VSwapLoader.LoadWallTextures(vswapPath);
                if (textures.Count == 0)
                    return null;

                const int texSize = VSwapLoader.TextureSize; // 64
                int rows = (int)Math.Ceiling(textures.Count / (double)columns);

                int cellSize = texSize + padding;
                int atlasWidth = columns * cellSize + padding;
                int atlasHeight = rows * cellSize + padding;

                var bitmap = new WriteableBitmap(
                    atlasWidth,
                    atlasHeight,
                    96, 96,
                    PixelFormats.Bgra32,
                    null);

                int[] pixels = new int[atlasWidth * atlasHeight];

                // Fill the background (dark gray frame between the squares)
                int bgColor = unchecked((int)0xFF222222);
                for (int i = 0; i < pixels.Length; i++)
                    pixels[i] = bgColor;

                // Draw each 64x64 texture into the grid
                for (int index = 0; index < textures.Count; index++)
                {
                    int col = index % columns;
                    int row = index / columns;

                    int startX = padding + col * cellSize;
                    int startY = padding + row * cellSize;

                    int[] tex = textures[index];

                    for (int texY = 0; texY < texSize; texY++)
                    {
                        int dstRowOffset = (startY + texY) * atlasWidth + startX;
                        for (int texX = 0; texX < texSize; texX++)
                        {
                            // Note: The VSWAP texture is stored in column-major order (texX * 64 + texY),
                            // whereas WriteableBitmap expects row-major order (y * width + x)
                            pixels[dstRowOffset + texX] = tex[texX * texSize + texY];
                        }
                    }
                }

                bitmap.WritePixels(
                    new Int32Rect(0, 0, atlasWidth, atlasHeight),
                    pixels,
                    atlasWidth * 4,
                    0);

                return bitmap;
            }
        }

        /// <summary>
        /// Loads all sprites (indices spriteStart .. soundStart - 1) from VSWAP.WL1.
        /// Each sprite is returned as a 64x64 int[] (0xAARRGGBB) in row-major order (y * 64 + x),
        /// where transparent pixels have alpha == 0.
        /// </summary>
        public static List<int[]> LoadSprites(string vswapPath)
        {
            uint[] palette = BuildWolfPalette();
            var sprites = new List<int[]>();

            using (var fs = new FileStream(vswapPath, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs))
            {
                ushort numChunks = br.ReadUInt16();
                ushort spriteStart = br.ReadUInt16();
                ushort soundStart = br.ReadUInt16();

                uint[] chunkOffsets = new uint[numChunks];
                for (int i = 0; i < numChunks; i++)
                    chunkOffsets[i] = br.ReadUInt32();

                ushort[] chunkLengths = new ushort[numChunks];
                for (int i = 0; i < numChunks; i++)
                    chunkLengths[i] = br.ReadUInt16();

                int endChunk = (soundStart > spriteStart && soundStart <= numChunks) ? soundStart : numChunks;

                for (int i = spriteStart; i < endChunk; i++)
                {
                    int[] pixels = new int[TextureSize * TextureSize];

                    if (chunkOffsets[i] > 0 && chunkLengths[i] > 4 && chunkLengths[i] < 4096)
                    {
                        fs.Seek(chunkOffsets[i], SeekOrigin.Begin);
                        byte[] data = br.ReadBytes(chunkLengths[i]);

                        ushort leftPix = BitConverter.ToUInt16(data, 0);
                        ushort rightPix = BitConverter.ToUInt16(data, 2);

                        // Verify that it is indeed a valid 64x64 sprite header.
                        if (leftPix < TextureSize && rightPix < TextureSize && leftPix <= rightPix)
                        {
                            int numCols = rightPix - leftPix + 1;
                            int pixelPoolPos = 4 + numCols * 2;

                            for (int col = 0; col < numCols; col++)
                            {
                                int texX = leftPix + col;
                                if (4 + col * 2 + 1 >= data.Length)
                                    break;

                                ushort cmdOffset = BitConverter.ToUInt16(data, 4 + col * 2);
                                int pos = cmdOffset;

                                while (pos + 5 < data.Length)
                                {
                                    ushort endRow = (ushort)(BitConverter.ToUInt16(data, pos) / 2);
                                    if (endRow == 0)
                                        break;

                                    ushort startRow = (ushort)(BitConverter.ToUInt16(data, pos + 4) / 2);
                                    pos += 6;

                                    for (int texY = startRow; texY < endRow; texY++)
                                    {
                                        if (pixelPoolPos < data.Length && texY >= 0 && texY < TextureSize)
                                        {
                                            byte colorIndex = data[pixelPoolPos++];
                                            pixels[texY * TextureSize + texX] = unchecked((int)palette[colorIndex]);
                                        }
                                    }
                                }
                            }
                        }
                    }

                    sprites.Add(pixels);
                }
            }

            return sprites;
        }

        //Load sounds
        public static List<SoundPlayer> LoadSounds(string vswapPath)
        {
            var sounds = new List<SoundPlayer>();

            using (var fs = new FileStream(vswapPath, FileMode.Open, FileAccess.Read))
            using (var br = new BinaryReader(fs))
            {
                ushort numChunks = br.ReadUInt16();
                ushort spriteStart = br.ReadUInt16();
                ushort soundStart = br.ReadUInt16();

                uint[] chunkOffsets = new uint[numChunks];
                for (int i = 0; i < numChunks; i++)
                    chunkOffsets[i] = br.ReadUInt32();

                ushort[] chunkLengths = new ushort[numChunks];
                for (int i = 0; i < numChunks; i++)
                    chunkLengths[i] = br.ReadUInt16();

                // The sounds range from soundStart to numChunks - 1
                // (In Wolf3D, the last chunk is sometimes a mapping table, so we only include chunks containing sound data)
                for (int i = soundStart; i < numChunks; i++)
                {
                    if (chunkOffsets[i] > 0 && chunkLengths[i] > 16)
                    {
                        fs.Seek(chunkOffsets[i], SeekOrigin.Begin);
                        byte[] pcmData = br.ReadBytes(chunkLengths[i]);

                        MemoryStream wavStream = BuildWavStream(pcmData, sampleRate: 7000);
                        var player = new SoundPlayer(wavStream);
                        player.Load();
                        sounds.Add(player);
                    }
                }
            }

            return sounds;
        }

        private static MemoryStream BuildWavStream(byte[] pcm8BitUnsigned, int sampleRate)
        {
            var ms = new MemoryStream(44 + pcm8BitUnsigned.Length);
            var bw = new BinaryWriter(ms);

            int dataLength = pcm8BitUnsigned.Length;
            int fileLength = 36 + dataLength;

            // RIFF WAV-header for 8-bits mono PCM (7000 Hz)
            bw.Write(new char[] { 'R', 'I', 'F', 'F' });
            bw.Write(fileLength);
            bw.Write(new char[] { 'W', 'A', 'V', 'E' });
            bw.Write(new char[] { 'f', 'm', 't', ' ' });
            bw.Write(16);                // Subchunk1Size (PCM)
            bw.Write((short)1);          // AudioFormat (1 = PCM)
            bw.Write((short)1);          // NumChannels (1 = Mono)
            bw.Write(sampleRate);        // SampleRate (7000 Hz i Wolf3D)
            bw.Write(sampleRate);        // ByteRate
            bw.Write((short)1);          // BlockAlign
            bw.Write((short)8);          // BitsPerSample (8-bit)
            bw.Write(new char[] { 'd', 'a', 't', 'a' });
            bw.Write(dataLength);
            bw.Write(pcm8BitUnsigned);

            ms.Position = 0;
            return ms;
        }

        public static SoundPlayer CreateSynthPickupSound(int startFreq, int endFreq, int durationMs = 110)
        {
            int sampleRate = 22050;
            int samples = (sampleRate * durationMs) / 1000;
            byte[] pcm = new byte[samples];

            double phase = 0;
            for (int i = 0; i < samples; i++)
            {
                double t = i / (double)samples;
                double freq = startFreq + (endFreq - startFreq) * t;
                phase += (2.0 * Math.PI * freq) / sampleRate;

                // Soft square/sine wave with a fast fade-out
                double wave = Math.Sin(phase) >= 0 ? 0.6 : -0.6;
                double envelope = 1.0 - t;
                pcm[i] = (byte)(128 + wave * envelope * 90);
            }

            var player = new SoundPlayer(BuildWavStream(pcm, sampleRate));
            player.Load();
            return player;
        }

        public static SoundPlayer CreateKnifeSwishSound()
        {
            int sampleRate = 22050;
            int durationMs = 95;
            int samples = (sampleRate * durationMs) / 1000;
            byte[] pcm = new byte[samples];
            var rng = new Random(42);

            double phase = 0;
            for (int i = 0; i < samples; i++)
            {
                double t = i / (double)samples;
                // Rapid downward frequency sweep + light white noise (rushing air sound)
                double freq = 950 - (720 * t);
                phase += (2.0 * Math.PI * freq) / sampleRate;

                double tone = Math.Sin(phase) * 0.4;
                double noise = (rng.NextDouble() * 2.0 - 1.0) * 0.6;
                double envelope = Math.Sin(t * Math.PI); // Soft start and end

                double sample = (tone + noise) * envelope;
                pcm[i] = (byte)(128 + sample * 100);
            }

            var player = new SoundPlayer(BuildWavStream(pcm, sampleRate));
            player.Load();
            return player;
        }
    }
}
