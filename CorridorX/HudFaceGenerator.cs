using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CorridorX
{
    public static class HudFaceGenerator
    {
        public static WriteableBitmap CreateFaceBitmap(int health, int lookDir)
        {
            const int w = 24;
            const int h = 28;
            var bmp = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
            byte[] px = new byte[w * h * 4];

            // Background (dark blue)
            FillRect(px, w, h, 0, 0, w, h, 0, 0, 68);

            // Hair (blonde/brown Wolf3D hair)
            FillRect(px, w, h, 5, 2, 14, 5, 165, 115, 45);
            FillRect(px, w, h, 4, 4, 16, 4, 145, 95, 35);

            // Face (skin tone)
            FillRect(px, w, h, 5, 7, 14, 16, 225, 170, 130);
            FillRect(px, w, h, 6, 23, 12, 3, 210, 155, 115); // Haka

            // Eyebrow
            FillRect(px, w, h, 6, 10, 4, 1, 110, 70, 25);
            FillRect(px, w, h, 14, 10, 4, 1, 110, 70, 25);

            if (health <= 0)
            {
                // Death: closed eyes (X) and blood
                FillRect(px, w, h, 6, 12, 4, 1, 80, 20, 20);
                FillRect(px, w, h, 14, 12, 4, 1, 80, 20, 20);
                FillRect(px, w, h, 7, 16, 10, 8, 190, 15, 15);
            }
            else
            {
                // Eyes (looking left, straight ahead, or right)
                FillRect(px, w, h, 6, 12, 4, 2, 255, 255, 255);
                FillRect(px, w, h, 14, 12, 4, 2, 255, 255, 255);
                int pupilOffset = lookDir < 0 ? 0 : (lookDir > 0 ? 2 : 1);
                FillRect(px, w, h, 6 + pupilOffset, 12, 2, 2, 30, 80, 180);
                FillRect(px, w, h, 14 + pupilOffset, 12, 2, 2, 30, 80, 180);

                // Nose
                FillRect(px, w, h, 11, 13, 2, 5, 195, 140, 100);

                // Mouth
                FillRect(px, w, h, 8, 20, 8, 2, 150, 75, 70);

                // Blood spatter at lower health
                if (health < 70)
                {
                    FillRect(px, w, h, 6, 15, 2, 5, 200, 20, 20);
                    FillRect(px, w, h, 15, 19, 3, 4, 200, 20, 20);
                }
                if (health < 35)
                {
                    FillRect(px, w, h, 8, 8, 4, 3, 210, 15, 15);
                    FillRect(px, w, h, 10, 21, 5, 4, 210, 15, 15);
                }
            }

            bmp.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0);
            return bmp;
        }

        private static void FillRect(byte[] px, int w, int h, int sx, int sy, int rw, int rh, byte r, byte g, byte b)
        {
            for (int y = sy; y < sy + rh && y < h; y++)
            {
                for (int x = sx; x < sx + rw && x < w; x++)
                {
                    if (x < 0 || y < 0) continue;
                    int idx = (y * w + x) * 4;
                    px[idx] = b;
                    px[idx + 1] = g;
                    px[idx + 2] = r;
                    px[idx + 3] = 255;
                }
            }
        }
    }
}
