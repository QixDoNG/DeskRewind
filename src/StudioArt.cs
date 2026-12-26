// Original pixel art for DeskRewind. SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace DeskRewind
{
    internal static class StudioArt
    {
        // Studio renders one independently sized room per conversation. More
        // horizontal space extends walls and windows, never the sprites.
        internal const int SeatHeight=66;
        internal static Bitmap Seat(int pitch,int variant,Color color,bool occupied,bool active)
        {
            var room=new Room(1,Math.Max(50,Math.Min(4096,pitch)),variant);
            room.Compose(new[]{color},active?0:-1,new[]{occupied});
            return room.Bitmap();
        }
        internal static Bitmap Seat(int pitch,int variant,Color color,bool occupied,bool active,string role,string state)
        {
            var room=new Room(1,Math.Max(50,Math.Min(4096,pitch)),Math.Max(0,variant)%6);
            room.Office(color,occupied,active,role,state);
            return room.Bitmap();
        }
        internal static int[] SeatPixels(int pitch,int variant,Color color,bool occupied,bool active,string role,string state,int frame)
        {
            var room=new Room(1,pitch,variant);
            room.Office(color,occupied,active,role,state,frame);
            return room.Colors;
        }
        // One continuous room: no hard-coded window widths or external assets.
        public static void Draw(Graphics g, Rectangle bounds, Color[] colors, int activeIndex, bool[] connected)
        {
            if (bounds.Width < 1 || bounds.Height < 1) return;
            if (colors == null || colors.Length == 0)
            {
                using (var brush = new SolidBrush(Color.FromArgb(56, 43, 74)))
                    g.FillRectangle(brush, bounds);
                return;
            }
            int pitch = (int)Math.Round(Room.Height * (double)bounds.Width / bounds.Height / colors.Length);
            var room = new Room(colors.Length, Math.Max(50, Math.Min(96, pitch)));
            room.Compose(colors, activeIndex, connected);
            using (var bitmap = room.Bitmap())
            {
                var state = g.Save();
                try
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(bitmap, bounds, 0, 0, bitmap.Width, bitmap.Height, GraphicsUnit.Pixel);
                }
                finally { g.Restore(state); }
            }
        }

        private sealed class Room
        {
            internal const int Height = SeatHeight;
            private const int Ink = 0x352840, Shade = 0x573650, Oak = 0x985059, Honey = 0xe68c5d;
            private const int Sun = 0xffcb80, Cream = 0xffedb2, Teal = 0x28505b, Leaf = 0x359574;
            private const int Mint = 0x8bd372, Plum = 0x443456, Glass = 0x282943;
            private readonly int count, step, width;
            private readonly int[] pixels;
            private readonly Random random;
            private readonly int variant;
            internal int[] Colors {get{return pixels;}}
            private int tint,phase;

            internal Room(int seats, int pitch,int variant=-1)
            {
                this.variant=variant;
                random=new Random(73+Math.Max(0,variant)*17);
                count = seats;
                step = pitch;
                width = count * step;
                pixels = new int[width * Height];
            }

            internal Bitmap Bitmap()
            {
                var b = new Bitmap(width, Height, PixelFormat.Format32bppRgb);
                var data = b.LockBits(new Rectangle(0, 0, width, Height),
                    ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
                try { Marshal.Copy(pixels, 0, data.Scan0, pixels.Length); }
                finally { b.UnlockBits(data); }
                return b;
            }

            // Integer coordinates keep the artwork crisp when scaling for display DPI.
            private void R(int x, int y, int w, int h, int rgb)
            {
                int left = Math.Max(x, 0), right = Math.Min(width, x + w);
                int bottom = Math.Min(Height, y + h);
                for (int row = Math.Max(y, 0); row < bottom; row++)
                {
                    int start = row * width;
                    for (int col = left; col < right; col++) pixels[start + col] = rgb;
                }
            }

            private static int Mix(int a, int b, int percent)
            {
                int c = 0;
                for (int shift = 0; shift < 24; shift += 8)
                {
                    int u = (a >> shift) & 255, v = (b >> shift) & 255;
                    c |= ((u * (100 - percent) + v * percent) / 100) << shift;
                }
                return c;
            }

            private void Gradient(int x, int y, int w, int h, int a, int b)
            {
                for (int i = 0; i < h; i++)
                    R(x, y + i, w, 1, Mix(a, b, 100 * i / (h - 1)));
            }

            private void Disk(int x, int y, int rx, int ry, int rgb)
            {
                for (int dy = -ry; dy <= ry; dy++)
                {
                    int dx = (int)Math.Round(rx * Math.Sqrt(1.0 - dy * dy / (double)(ry * ry)));
                    R(x - dx, y + dy, 1 + 2 * dx, 1, rgb);
                }
            }

            internal void Compose(Color[] colors, int active, bool[] connected)
            {
                tint=colors[0].ToArgb()&0xffffff;
                if(variant>=0){
                    Gradient(0,0,width,44,Mix(0xbf795f,tint,45),Mix(0xffdf9f,tint,16));
                }else
                Gradient(0, 0, width, 44, 0xd37a60, 0xffdf99);
                R(0, 43, width, 3, Oak);
                R(0, 44, width, 1, Honey);
                Gradient(0, 46, width, 20, 0x9d5460, 0xcb785c);
                for (int y = 46; y < Height; y += 5)
                {
                    R(0, y, width, 1, 0x844958);
                    for (int x = (y / 5 % 3) * 11; x < width; x += 33)
                    {
                        R(x, y, 1, 5, 0x92525a);
                        R(x + 1, y + 1, 31, 1, 0xdc8967);
                        R(x + random.Next(22), y + 3, 4 + random.Next(7), 1, 0xb4665d);
                    }
                }
                for (int i = 0; i < count; i++)
                {
                    int x = i * step + step / 2;
                    if (variant==0||variant==3||(count >= 4 && (i == 0 || i == count - 1)) ||
                        (count >= 8 && i == 3)) Bookshelf(x);
                    else Window(x, i == count / 2);
                }
                R(0, 0, width, 3, Ink);
                R(0, 3, width, 1, Oak);
                for (int x = 0; x < width; x += 14) R(x, 2, 8, 1, Shade);
                for (int i = 1; i < count; i++)
                {
                    int x = i * step;
                    Lamp(x);
                    if (i % 2 == 1)
                    {
                        R(x - 5, 43, 11, 14, Ink);
                        for (int y = 44; y <= 52; y += 4)
                        {
                            R(x - 4, y, 9, 3, Oak);
                            R(x - 4, y, 9, 1, Honey);
                            R(x - 1, y + 1, 3, 1, Sun);
                        }
                        R(x - 6, 42, 13, 1, Sun);
                        Plant(x, 42, 8);
                    }
                    else Plant(x, 57, 17);
                }
                Plant(3, 55, 21);
                Plant(width - 4, 55, 17);
                for (int i = 0; i < count; i++)
                {
                    bool live = connected != null && i < connected.Length && connected[i];
                    Desk(i * step + step / 2, variant<0?i:variant, colors[i].ToArgb() & 0xffffff, live, i == active);
                }
                if(variant>=0){
                    R(0,4,1,62,Shade);R(width-1,4,1,62,Shade);
                    if(variant==3&&width>88)Cat(width-13,62);
                    if(variant==5&&width>88)Cat(12,62);
                }
                if (count > 1) Cat(step * (count - 1), 62);
            }

            private void Window(int x, bool sunset)
            {
                int w = (step - 15) / 2, left = x - w;
                R(left - 2, 4, w * 2 + 5, 34, 0xb06062);
                R(left - 1, 5, w * 2 + 3, 31, Ink);
                int sky=variant>=0?Mix(0x606ca9,tint,36):0x7181bd;
                int dusk=variant==2?0x9fdfdb:variant==4?0xd7bbec:variant==5?0xffdaaa:0xffb58c;
                Gradient(left, 6, w * 2 + 1, 17, sky, dusk);
                Gradient(left, 23, w * 2 + 1, 12, variant>=0?dusk:0xffcb8e, 0xffdf91);
                if (sunset)
                {
                    Disk(x + 8, 15, 7, 7, 0xffcb8c);
                    Disk(x + 8, 15, 5, 5, 0xfff4b6);
                }
                for (int i = 0; i < 5; i++)
                {
                    int cx = left + 6 + random.Next(2 * w - 12), cy = 8 + random.Next(11);
                    int cloud = cy > 13 ? 0xffe3ac : 0xf9b2ac;
                    R(cx - 5, cy, 11, 1, cloud);
                    R(cx - 3, cy - 1, 5, 1, cloud);
                    R(cx - 1, cy - 2, 2, 1, cloud);
                }
                for (int i = 0; i <= 2 * w; i++)
                {
                    int y = 24 + (int)(Math.Sin((left + i) * .18) * 3 + Math.Cos(i * .35) * 1.5);
                    R(left + i, y, 1, 35 - y, 0xb97996);
                }
                for (int j = 0; j < 2; j++)
                {
                    for (int p = left; p < left + w * 2; )
                    {
                        int y = 22 + random.Next(9) + j * 3;
                        int size = Math.Min(4 + random.Next(4), left + w * 2 - p);
                        int skyline = j == 0 ? 0x736189 : 0x474969;
                        R(p, y, size, 35 - y, skyline);
                        if (size >= 5 && random.Next(3) == 0) R(p + 2, y - 3, 1, 3, skyline);
                        for (int bx = p + 1; bx < p + size - 1; bx += 2)
                            for (int by = y + 1; by < 34; by += 3)
                                if (random.Next(4) != 0) R(bx, by, 1, 1, random.Next(3) == 0 ? Sun : 0xacadc8);
                        p += size;
                    }
                }
                R(x, 5, 1, 30, Shade);
                R(left, 19, w * 2 + 1, 1, Shade);
                R(left - 3, 35, w * 2 + 7, 3, Oak);
                R(left - 3, 35, w * 2 + 7, 1, Sun);
            }

            private void Bookshelf(int x)
            {
                int w = (step - 15) / 2;
                int[] covers = { 0xd35e5b, 0x499583, Sun, 0x8769a1, Cream, 0x6a8db4 };
                R(x - w - 2, 7, w * 2 + 5, 27, Oak);
                R(x - w - 1, 9, w * 2 + 3, 23, Shade);
                for (int y = 19; y < 33; y += 12)
                {
                    for (int b = x - w + 1; b < x + w - 1; )
                    {
                        int height = random.Next(5, 10), bw = random.Next(2, 4);
                        R(b, y - height, bw, height, covers[random.Next(covers.Length)]);
                        R(b, y - height + 1, bw - 1, 1, 0xffd89c);
                        if (height > 6) R(b, y - 2, bw - 1, 1, Oak);
                        b += bw + random.Next(2);
                    }
                    R(x - w - 1, y, 2 * w + 3, 2, Honey);
                    R(x - w - 1, y, 2 * w + 3, 1, Sun);
                }
                R(x - w - 3, 7, w * 2 + 7, 1, Sun);
                R(x - 5, 9, 11, 11, Shade);
                Disk(x, 14, 5, 5, Ink);
                Disk(x, 14, 4, 4, Cream);
                R(x, 11, 1, 4, Oak);
                R(x, 14, 3, 1, Oak);
                Plant(x + w - 4, 19, 5);
            }

            private void Lamp(int x)
            {
                R(x, 3, 1, 10, Ink);
                Disk(x, 15, 6, 4, Ink);
                R(x - 7, 15, 15, 2, Ink);
                R(x - 4, 13, 3, 1, 0x876785);
                R(x - 7, 17, 15, 1, Honey);
                R(x - 5, 18, 11, 1, Sun);
                R(x - 2, 18, 5, 2, Cream);
            }

            private void Plant(int x, int bottom, int height)
            {
                int y = bottom - 6;
                R(x - 3, y + 1, 7, 5, Ink);
                R(x - 2, y + 1, 5, 4, 0xc6664d);
                R(x - 2, y + 1, 2, 4, Honey);
                R(x - 4, y, 9, 2, Ink);
                R(x - 3, y, 7, 1, Sun);
                R(x, y - height, 1, height, Teal);
                for (int i = 0; i < height - 1; i += 2)
                {
                    int dx = (i % 4 == 0 ? 1 : -1) * (height < 7 ? 2 : 3);
                    R(x + Math.Min(dx, 0), y - 2 - i, Math.Abs(dx) + 1, 1, Teal);
                    Disk(x + dx, y - 3 - i, 2, 2, Teal);
                    R(x + dx - 1, y - 4 - i, 3, 2, i % 4 == 0 ? Leaf : Mint);
                }
                R(x - 1, y - height - 2, 3, 3, Leaf);
                R(x - 1, y - height - 2, 2, 1, Mint);
            }

            private void Desk(int x, int i, int accent, bool live, bool active)
            {
                int w = Math.Min(33, step / 2 - 6), screen = x + 9;
                int trim = live || active ? accent : Mix(accent, Shade, 42);
                Disk(x, 58, w + 1, 3, 0x854556);
                if (active)
                {
                    R(x - w, 57, w * 2 + 1, 4, Ink);
                    R(x - w + 1, 58, w * 2 - 1, 2, accent);
                    R(x - 1, 60, 3, 1, Cream);
                    R(x - 3, 61, 7, 2, Cream);
                    R(x - 5, 63, 11, 2, Cream);
                }
                R(x - w + 2, 51, 4, 8, Ink);
                R(x + w - 5, 51, 4, 8, Ink);
                R(x - w + 3, 51, 2 * w - 5, 3, Shade);
                R(x - 13, 52, 4, 6, Ink);
                R(x - 5, 52, 4, 6, Ink);
                // Chair silhouette remains when a slot has no window bound.
                R(x - 15, 34, 16, 13, Ink);
                R(x - 13, 32, 12, 13, Ink);
                R(x - 14, 35, 14, 11, Mix(trim, Plum, 45));
                R(x - 13, 33, 12, 2, trim);
                R(x - 12, 36, 10, 6, Mix(trim, Ink, 60));
                if (live) Person(x - 7, 24, i, accent);
                else if (i % 2 == 0) Cat(x - 8, 45);
                R(x - w, 45, w * 2 + 1, 7, Ink);
                R(x - w + 1, 46, w * 2 - 1, 4, Sun);
                R(x - w + 1, 47, w * 2 - 1, 2, Honey);
                R(x - w + 1, 49, w * 2 - 1, 1, Oak);
                R(x - w + 1, 50, w * 2 - 1, 1, trim);
                if (active) R(x - w + 1, 49, w * 2 - 1, 1, Mix(accent, Cream, 42));
                Monitor(screen, i, trim, live);
                R(x - 11, 47, 13, 1, Shade);
                R(x - 10, 46, 11, 1, 0xf3c4a3);
                for (int key = -9; key < 1; key += 2) R(x + key, 46, 1, 1, Oak);
                if (w >= 22)
                {
                    int cup = x - w + 3;
                    R(cup - 1, 43, 2, 3, Shade);
                    R(cup, 42, 6, 5, Ink);
                    R(cup + 1, 42, 4, 4, Cream);
                    R(cup + 1, 42, 4, 1, Oak);
                    if (live)
                    {
                        R(cup + 2, 39, 1, 2, Cream);
                        R(cup + 3, 37, 1, 2, Cream);
                    }
                }
                if (w >= 26) Plant(x + w - 4, 47, 4);
                if (active)
                {
                    int px = x - 7;
                    for (int n = 0; n < 6; n++)
                    {
                        R(px - 5 + n, 13 + n, 11 - n * 2, 1, Ink);
                        if (n > 0 && n < 5) R(px - 4 + n, 13 + n, 9 - n * 2, 1, Cream);
                    }
                }
            }

            private void Monitor(int x, int i, int color, bool live)
            {
                R(x - 2, 42, 5, 5, Ink);
                R(x - 5, 46, 11, 1, Ink);
                R(x - 9, 31, 19, 13, Ink);
                R(x - 8, 32, 17, 10, live ? Mix(color, Cream, 30) : 0x73617b);
                R(x - 7, 33, 15, 8, Glass);
                R(x + 6, 43, 1, 1, live ? Mint : Honey);
                if (!live)
                {
                    Disk(x - 1, 36, 2, 2, 0xd5bca8);
                    Disk(x, 35, 2, 2, Glass);
                    R(x + 4, 36, 1, 1, Sun);
                }
                else if (i % 4 == 1)
                {
                    Gradient(x - 7, 33, 15, 8, 0x8d6bbc, Sun);
                    Disk(x - 4, 36, 1, 1, Cream);
                    R(x - 3, 38, 9, 3, Ink);
                    R(x, 35, 3, 6, Ink);
                    R(x + 1, 34, 1, 2, Ink);
                    R(x + 1, 39, 1, 2, Sun);
                }
                else if (i % 4 == 2)
                {
                    for (int n = 0; n < 7; n++)
                    {
                        int h = 1 + (n * 5 + 2) % 7;
                        R(x - 6 + n * 2, 41 - h, 1, h, n % 3 == 0 ? Cream : color);
                    }
                }
                else
                {
                    R(x - 6, 34, 8, 1, Cream);
                    R(x - 4, 36, 10, 1, color);
                    R(x - 4, 38, 5, 1, Mix(color, Cream, 60));
                    R(x - 6, 40, 4, 1, color);
                }
            }

            private void Person(int x, int y, int i, int tint)
            {
                int[] skin = { 0xffce98, 0xf4a975, 0xffc190, 0xffd3aa, 0xcd825b, 0x9f6148, 0xfbb279, 0xffcbae, 0xdb916a };
                int[] hair = { 0x594068, 0xac493b, 0x253456, 0x933f59, 0x543548, 0x453046, 0x7d4b3a, 0x683b4d, 0x4e3552 };
                int face = skin[i % 9], locks = hair[i % 9];
                R(x - 7, y + 15, 15, 6, Ink);
                R(x - 6, y + 16, 13, 5, tint);
                R(x - 2, y + 16, 5, 2, Cream);
                R(x - 4, y + 19, 3, 2, face);
                R(x + 4, y + 19, 3, 2, face);
                if (i % 3 == 0)
                {
                    Disk(x - 5, y + 2, 4, 4, Ink);
                    Disk(x - 5, y + 2, 3, 3, locks);
                    if (i == 3) { Disk(x + 5, y + 2, 4, 4, Ink); Disk(x + 5, y + 2, 3, 3, locks); }
                }
                R(x - 6, y, 13, 15, Ink);
                R(x - 8, y + 2, 17, 11, Ink);
                R(x - 4, y + 14, 9, 2, Ink);
                R(x - 7, y + 3, 15, 9, locks);
                R(x - 5, y + 1, 11, 5, locks);
                R(x - 5, y + 6, 12, 7, face);
                R(x - 4, y + 12, 10, 2, face);
                R(x - 3, y + 14, 7, 1, face);
                R(x - 6, y + 10, 1, 2, face);
                R(x - 5, y + 5, 3, 2, locks);
                R(x, y + 5, 2, 2, locks);
                R(x - 2, y + 8, 1, 3, Ink);
                R(x + 4, y + 8, 1, 3, Ink);
                R(x, y + 12, 2, 1, Shade);
                R(x - 4, y + 11, 2, 1, 0xe77c65);
                R(x + 4, y + 11, 2, 1, 0xe77c65);
                if (i % 4 == 0 || i == 5)
                {
                    R(x - 4, y + 7, 11, 4, Ink);
                    for (int k = -3; k < 5; k += 6)
                    {
                        R(x + k, y + 8, 3, 2, Mix(face, Cream, 55));
                        R(x + k + 1, y + 8, 1, 2, Ink);
                    }
                }
                if (i % 4 == 1 || i == 6)
                {
                    R(x - 5, y, 11, 2, Ink);
                    R(x - 7, y + 2, 2, 4, tint);
                    R(x + 6, y + 2, 2, 4, tint);
                    for (int p = -9; p <= 6; p += 15)
                    {
                        R(x + p, y + 5, 4, 8, Ink);
                        R(x + p + 1, y + 6, 2, 6, tint);
                        R(x + p + 1, y + 6, 2, 1, Sun);
                    }
                }
                else if (i == 2 || i == 4 || i == 7)
                {
                    R(x - 6, y - 2, 13, 6, Ink);
                    R(x - 5, y - 1, 11, 4, tint);
                    R(x - 7, y + 2, 18, 3, Ink);
                    R(x - 6, y + 2, 16, 2, tint);
                    R(x, y, 2, 2, Cream);
                }
                else
                {
                    R(x - 5, y + 2, 4, 1, Mix(locks, Honey, 40));
                    R(x + 4, y + 4, 3, 1, tint);
                }
            }

            // A postcard per seat. Furniture stays at a fixed pixel pitch.
            // The room theme, character and assigned equipment are independent.
            internal void Office(Color color,bool occupied,bool active,string role,string state,int frame=0)
            {
                phase=frame;
                int x=width/2, v=variant;
                tint=color.ToArgb()&0xffffff;
                int[] walls={0xd68a97,0x356b7b,0x704285,0x344e81,0x995249,0x689e83};
                int wood=Mix(walls[v],Shade,45), light=Mix(walls[v],Sun,52);
                Gradient(0,0,width,43,walls[v],light);
                for(int i=2;i<width-1;i+=5)R(i,3,1,40,Mix(walls[v],light,45));
                if(v==4)Bookshelf(x);
                else Vista(x,v);
                R(0,0,width,3,Ink);R(0,2,width,1,wood);
                R(0,42,width,4,wood);R(0,43,width,1,light);
                Gradient(0,46,width,20,wood,light);
                for(int j=46;j<66;j+=5){
                    R(0,j,width,1,wood);
                    for(int i=(j%3)*10;i<width;i+=30){
                        R(i,j,1,5,wood);R(i+1,j+1,21,1,light);
                    }
                }
                if(width>=96){
                    // Small room-specific props in the extra space on wide screens.
                    int cx=x-Math.Min(35,x-13);
                    if(v==0){
                        // Two pinned colour proofs.
                        for(int i=0;i<2;i++){
                            int px=cx+i*11;
                            R(px-1,9+i*4,11,13,Shade);R(px,9+i*4,10,12,Cream);
                            R(px+1,10+i*4,8,8,i==0?0x769ad4:0xea856f);
                            Disk(px+5,14+i*4,3,3,i==0?Sun:0x966798);
                            R(px+4,8+i*4,2,2,0xe45560);
                        }
                    }else if(v==1){
                        // An outlying moon and its orbit.
                        Disk(cx+9,17,5,5,0x5dabbd);Disk(cx+8,16,4,4,0xb4e3d3);
                        R(cx+6,14,3,2,0x8acabf);R(cx+9,18,2,1,0x8acabf);
                    }else if(v==3){
                        R(cx+2,13,16,11,Ink);R(cx+3,14,14,9,0xe05aae);
                        R(cx+4,15,12,7,Plum);
                        for(int k=0;k<3;k++){
                            R(cx+5+k,16+k,1,1,Cream);R(cx+5+k,20-k,1,1,Cream);
                        }
                        R(cx+9,20,5,1,0x74eac9);
                    }else if(v==5){
                        for(int i=0;i<3;i++){
                            int px=cx+8+i*22,py=12+3*(i%2);
                            R(px,3,1,py-3,Teal);Plant(px,py+9,4);
                        }
                    }
                }
                if(width>=70){
                    int edge=Math.Min(49,x-9);
                    if(v==0||v==4||v==5){
                        Plant(x-edge,55,15+v);Plant(x+edge,54,16);
                        if(v!=5)Lamp(x+edge);
                    }else if(v==2){
                        for(int sign=-1;sign<=1;sign+=2){
                            int c=x+sign*edge;
                            R(c-6,25,13,27,Ink);R(c-5,26,11,24,Plum);
                            for(int i=0;i<2;i++){
                                Disk(c,32+12*i,5,5,Ink);Disk(c,32+12*i,4,4,i==1?0xb35ab1:0x5577a7);
                                Disk(c,32+12*i,3,3,Plum);Disk(c,32+12*i,1,1,Cream);
                            }
                            Disk(c,13,6,6,Ink);Disk(c,13,4,4,Plum);Disk(c,13,2,2,0xf3788c);R(c,13,1,1,Cream);
                        }
                    }else{
                        Plant(x-edge,55,20);Lamp(x-edge+1);
                        R(x+edge-6,32,13,22,Ink);
                        for(int i=0;i<4;i++){
                            R(x+edge-5,33+i*5,11,4,Plum);R(x+edge-4,34+i*5,5,1,0x748fa5);
                            R(x+edge+3,34+i*5,1,1,i==2?Sun:Mint);
                        }
                        Plant(x+edge,32,6);
                    }
                }
                int w=Math.Min(x-2,35),person=x-9;
                Disk(x,58,w,3,wood);
                if(active){
                    R(x-w,57,2*w+1,5,Ink);R(x-w+1,58,2*w-1,3,tint);
                    R(x-1,61,3,1,Cream);R(x-3,62,7,1,Cream);R(x-5,63,11,2,Cream);
                }
                R(x-w+2,51,2*w-3,4,Ink);
                for(int i=-1;i<=1;i+=2){
                    R(x+i*(w-4)-2,52,5,8,Ink);R(x+i*(w-4)-1,53,2,6,wood);
                    R(person+i*4-2,54,5,5,Ink);R(person+i*4-1,56,3,1,Cream);
                }
                R(person-10,35,21,13,Ink);R(person-9,36,19,11,Mix(tint,Plum,42));
                if(occupied)Worker(person,v,state);
                R(x-w,46,w*2+1,7,Ink);R(x-w+1,47,w*2-1,5,Honey);
                R(x-w+1,47,w*2-1,2,Sun);R(x-w+1,50,w*2-1,1,Oak);
                R(x-w+1,51,w*2-1,1,active?Mix(tint,Cream,37):tint);
                if(occupied)Equipment(x+11,role,state=="busy");
                else Monitor(x+11,v,tint,false);
                if(w>=30){
                    int cup=x-w+4;
                    R(cup-4,43,3,4,Ink);R(cup-2,42,7,6,Ink);
                    R(cup-1,43,5,4,Cream);R(cup-1,43,5,1,Oak);
                    R(cup,39,1,2,Cream);R(cup+1,37,1,2,Cream);
                    if(v!=2)Plant(x+w-5,48,5);
                }
                if(v==4&&width>=82)Cat(x+32,63);
                if(occupied){
                    if(state=="wait")Placard(person);
                    else if(state=="idle")Sleep(person);
                    else Signal(person+4,state);
                }
                R(0,0,1,66,Ink);R(width-1,0,1,66,Ink);
            }

            private void Vista(int x,int v)
            {
                int[] zenith={0x6881bc,0x182344,0x312360,0x273566,0,0x70c4cd};
                int[] horizon={0xffb894,0x49b3a2,0xff6687,0x9887e7,0,0xffefad};
                int w=Math.Min(62,x-5),left=x-w;
                R(left-2,4,w*2+5,34,Shade);R(left-1,5,w*2+3,32,Ink);
                Gradient(left,6,w*2+1,29,zenith[v],horizon[v]);
                if(v==1||v==3||v==2){
                    for(int i=0;i<w;i++){
                        int sx=left+random.Next(w*2),sy=7+random.Next(16);
                        R(sx,sy,1,1,Cream);
                        if(i%11==0){R(sx,sy-1,1,3,Cream);R(sx-1,sy,3,1,Cream);}
                    }
                }else{
                    for(int i=0;i<w/5;i++){
                        int cx=left+4+random.Next(w*2-8),cy=9+random.Next(12);
                        R(cx-4,cy,9,1,0xffdfbd);R(cx-1,cy-1,4,1,Cream);
                    }
                }
                if(v==1){
                    Disk(x+10,16,6,6,0xcc674b);Disk(x+9,15,5,5,0xf3a858);
                    R(x+7,12,5,2,Cream);
                    for(int i=0;i<7;i++)R(x-1+i*3,19-i,4,1,Cream);
                }else if(v==2){
                    Disk(x+5,20,10,10,0xff9b68);Disk(x+5,19,9,9,Sun);
                    for(int i=0;i<4;i++)R(x-5,20+i*3,21,1,0xe65c8c);
                }else if(v==3){
                    Disk(x+9,14,6,6,Cream);Disk(x+11,12,5,5,0x49518e);
                }else Disk(x+9,15,6,6,0xfff3bd);
                for(int i=left;i<x+w;i+=4){
                    if(v==5||v==0){
                        int h=(int)(6+4*Math.Sin(i*.14)+random.Next(3));
                        R(i,35-h,4,h,v==5?0x538269:0xb37390);
                        R(i,34-h,2,2,v==5?Mint:0xef9986);
                    }else{
                        int y=21+random.Next(10);
                        R(i,y,4,35-y,v==1?Teal:0x393564);
                        for(int by=y+2;by<=33;by+=3)R(i+1,by,2,1,by%2==0?Sun:0x76dde4);
                    }
                }
                if(v!=2)R(x-1,6,2,29,Ink);
                R(left-2,35,w*2+5,3,Shade);R(left-2,35,w*2+5,1,Sun);
            }

            private void Worker(int x,int v,string state)
            {
                int[] skins={0xffd5ab,0xc57c57,0xa55a46,0xffbe87,0xffd295,0xffd18b};
                int[] hair={0x57335c,0xe7deb9,0xf98a38,0x304e87,0x933e41,0xe38b45};
                int[] shirts={0x7a66cd,0xede7ce,0xf26886,0x2678a0,0x529265,0x6c68c2};
                int face=skins[v],locks=hair[v],cloth=Mix(shirts[v],tint,20);
                bool done=state=="done",busy=state=="busy";
                bool sleep=state=="idle"||state=="waiting",wait=state=="wait";
                int y=done?19:sleep?25+phase:busy?22+(phase==2?1:0):21;
                // Jacket, collar, hands.
                R(x-8,37,17,10,Ink);R(x-7,38,15,8,cloth);
                R(x-3,39,7,3,v==0?0xff615c:Cream);R(x-2,42,5,1,Ink);
                R(x,43,1,3,v==1?0x42adc6:Cream);
                for(int s=-1;s<=1;s+=2){
                    if(done||(wait&&s<0)){
                        for(int i=0;i<4;i++){
                            int a=x+s*(7+i*2);
                            R(a-2,38-i*2,6,6,Ink);R(a-1,39-i*2,4,4,cloth);
                        }
                        R(x+s*13-2,28,5,6,Ink);R(x+s*13-1,29,3,4,face);
                    }else{
                        int dx=busy?s*5+2:s*5;
                        int lift=busy?(phase==(s<0?1:3)?3:phase==2?1:0):0;
                        R(x+dx-2,42-lift,5,5+lift,Ink);R(x+dx-1,43-lift,3,3,face);
                        if(lift>0)R(x+dx-1,46-lift,3,lift,cloth);
                    }
                }
                // Layered silhouettes: braid, silver quiff, curls, spikes, buns and ears.
                if(v==0){
                    R(x-10,y+6,8,15,Ink);R(x-9,y+6,6,14,locks);R(x-8,y+8,1,10,0x915e97);
                }
                if(v==4||v==2)for(int i=-1;i<=1;i+=2){
                    Disk(x+i*8,y+2,4,5,Ink);Disk(x+i*8,y+2,3,4,locks);
                    R(x+i*8-1,y-1,3,1,Honey);R(x+i*7-2,y+5,5,2,v==4?Mint:Cream);
                }
                R(x-7,y+1,15,16,Ink);R(x-9,y+4,19,10,Ink);
                R(x-5,y,11,19,Ink);R(x-6,y+1,13,14,locks);R(x-8,y+5,17,8,locks);
                int skinShade=Mix(face,Oak,27);
                R(x-6,y+7,14,8,skinShade);R(x-5,y+8,13,7,face);
                R(x-4,y+14,10,3,face);R(x-3,y+17,7,1,face);
                R(x-7,y+11,2,3,face);R(x-6,y+6,3,4,locks);
                R(x-1,y+6,2,2,locks);R(x+4,y+6,2,3,locks);
                if(v==0){
                    R(x-8,y-1,15,6,Ink);R(x-5,y-3,6,2,Ink);
                    R(x-10,y+1,20,4,Ink);R(x-9,y+2,18,2,0xa33950);
                    R(x-7,y,13,3,0xf05c58);R(x-4,y-2,4,3,0xf05c58);
                    R(x-7,y+1,7,1,Sun);R(x-6,y+6,4,2,0xfcbd61);
                }else if(v==1||v==3){
                    for(int k=0;k<5;k++){
                        int dx=x-8+k*3,dy=y+1-(k%3);
                        R(dx,dy,3,4,Ink);R(dx+1,dy+1,2,4,locks);
                        R(dx+2,dy+2,2,1,v==1?0xfff6de:0x6492da);
                    }
                    if(v==1){R(x-3,y+15,9,1,locks);R(x-2,y+16,7,2,locks);}
                }else if(v==2){
                    for(int i=0;i<3;i++){
                        int a=x+(i-1)*4;
                        Disk(a,y+5,4,3,locks);R(a-1,y+3,3,1,Sun);
                    }
                    R(x-6,y-2,13,3,Ink);R(x-5,y-1,11,1,0x56e3e8);
                    for(int s=-1;s<=1;s+=2){
                        int a=x+s*9;
                        R(a-2,y+6,5,9,Ink);R(a-1,y+7,3,6,0x4ab7cd);R(a,y+8,1,4,Cream);
                    }
                }else if(v==4){
                    R(x-7,y+2,15,2,0xc66b53);R(x-8,y+6,3,2,Sun);
                }else{
                    for(int s=-1;s<=1;s+=2){
                        int a=x+s*7;
                        for(int h=0;h<6;h++){
                            R(a-h/2,y-3+h,1+h,1,Ink);
                            if(h>1)R(a-h/2+1,y-3+h,h-1,1,0xf28464);
                        }
                        R(a-2,y+12,5,1,Ink);R(a-2,y+14,5,1,Ink);
                    }
                    R(x-2,y+13,6,4,Cream);R(x,y+13,2,1,0xc97058);
                }
                // Faces react independently of tools.
                if(v==1||v==3){
                    R(x-5,y+9,13,5,Ink);R(x,y+11,2,3,face);
                    for(int i=-4;i<4;i+=7)R(x+i,y+10,4,3,v==1?0xffe89c:0x7bebff);
                }
                for(int i=0;i<2;i++){
                    int eye=x-2+i*6+(busy?1:0);
                    if(sleep){
                        R(eye-1,y+12,3,1,Ink);R(eye-2,y+11,1,1,Ink);
                    }else if(done){
                        R(eye-1,y+11,3,1,Ink);R(eye,y+10,1,1,Ink);
                    }else{
                        R(eye,y+10,2,3,Ink);R(eye,y+10,1,1,0xffffdf);
                    }
                    R(x-5+i*10,y+13,2,1,0xe27763);
                }
                if(sleep)Disk(x+1,y+15,1,1,Ink);
                else if(done){R(x-1,y+14,5,2,Ink);R(x,y+16,3,1,0xf85d60);}
                else R(x,y+15,2,1,Ink);
            }

            private void Sleep(int x)
            {
                // Two rising pixel Zs, offset from the face.
                for(int i=0;i<2;i++){
                    int left=x+1+8*i+phase,y=14-7*i-phase*2,n=5+i*2;
                    for(int pass=0;pass<2;pass++){
                        int d=1-pass,c=pass==0?Ink:0xe4faff;
                        R(left-d,y-d,n+2*d,1+2*d,c);R(left-d,y+n-1-d,n+2*d,1+2*d,c);
                        for(int j=1;j<n-1;j++)R(left+n-1-j-d,y+j-d,1+2*d,1+2*d,c);
                    }
                }
            }
            private void Placard(int person)
            {
                int x=Math.Max(11,person-11);
                // A wooden handle ends in the raised fist, even in a narrow room.
                for(int i=0;i<=10;i++){
                    int a=x+(person-13-x)*i/10;
                    R(a-1,18+i,3,2,Ink);R(a,18+i,1,2,Honey);
                }
                R(x-10,5,21,16,Ink);R(x-9,4,19,18,Ink);
                R(x-9,6,19,14,Cream);R(x-8,5,17,16,Cream);
                R(x-8,7,17,12,0xffb02a);R(x-7,6,15,14,0xffb02a);
                R(x-3,7,6,2,Ink);R(x-4,8,2,3,Ink);R(x+2,8,2,4,Ink);
                R(x,11,3,2,Ink);R(x-1,12,2,3,Ink);R(x-1,16,2,2,Ink);
            }
            private void Signal(int x,string state)
            {
                if(state=="review"){
                    // A cobalt shield with a gold center, distinct from the
                    // raised yellow question board used for human attention.
                    int[] half={2,5,8,8,8,8,8,8,7,7,6,5,4,3,2,1,0};
                    for(int i=0;i<half.Length;i++){
                        int w=half[i];
                        R(x-w,3+i,2*w+1,1,Ink);
                        if(i>0&&w>0)R(x-w+1,3+i,2*w-1,1,Cream);
                        if(i>1&&w>2){
                            R(x-w+2,3+i,w-2,1,0x277ed0);
                            R(x,3+i,w-1,1,0x244b99);
                        }
                    }
                    R(x-1,7,3,1,Sun);R(x-2,8,5,3,Sun);
                    R(x-1,11,3,3,Sun);R(x,8,1,2,Cream);return;
                }
                if(state=="failed"||state=="check"){
                    bool failed=state=="failed";
                    R(x-8,6,17,10,Ink);R(x-5,3,11,16,Ink);
                    R(x-7,5,15,12,Ink);R(x-6,4,13,14,Ink);
                    R(x-7,6,15,10,Cream);R(x-5,4,11,14,Cream);R(x-6,5,13,12,Cream);
                    int c=failed?0xbf3045:0xb06010;
                    R(x-6,7,13,8,c);R(x-4,5,9,12,c);R(x-5,6,11,10,c);
                    if(failed){
                        for(int i=0;i<7;i++){
                            R(x-4+i,7+i,2,2,Cream);R(x+2-i,7+i,2,2,Cream);
                        }
                    }else{R(x-1,7,3,5,Cream);R(x-1,13,3,2,Cream);}
                    return;
                }
                bool done=state=="done";
                if(!done&&state!="busy"&&state!="waiting")return;
                int fill=done?0x00784f:0x343dac,mark=0xffffff;
                if(state=="waiting")fill=0x26617d;
                R(x-8,5,17,11,Ink);R(x-6,3,13,15,Ink);
                R(x-7,5,15,11,Cream);R(x-6,4,13,13,Cream);
                R(x-6,6,13,9,fill);R(x-5,5,11,11,fill);
                R(x-3,17,5,2,Ink);R(x-3,17,4,1,Cream);R(x-3,18,2,2,Ink);
                if(done){
                    for(int i=0;i<4;i++)R(x-5+i,9+i,2,2,mark);
                    for(int i=0;i<7;i++)R(x-2+i,12-i,2,2,mark);
                    for(int s=-1;s<=1;s+=2){
                        int a=x+12*s;
                        R(a-2,9,5,1,Sun);R(a,7,1,5,Sun);R(a-1,8,3,3,Cream);
                        R(a-1,16,2,2,0x6effaf);
                    }
                }else if(state=="waiting"){
                    R(x-1,6,2,6,mark);R(x,10,4,2,mark);
                    R(x+3,6+phase,2,2,Sun);
                }else{
                    R(x-4,6,9,1,mark);R(x-4,14,9,1,mark);
                    for(int i=0;i<4;i++){
                        R(x-3+i,7+i,7-2*i,1,i<2?mark:Sun);
                        R(x-3+i,13-i,7-2*i,1,i<2?Sun:mark);
                    }
                }
            }

            private void Equipment(int x,string role,bool busy)
            {
                if(role=="art"){
                    R(x-1,24,3,23,Ink);R(x,25,1,21,Honey);
                    R(x-9,27,19,16,Ink);R(x-8,28,17,14,0xfff3da);
                    Gradient(x-7,29,15,11,0x738ed4,Sun);
                    Disk(x+3,32,2,2,Cream);
                    for(int h=0;h<7;h++)R(x-3-h,34+h,1+h*2,1,0x705488);
                    for(int h=0;h<5;h++)R(x+3-h,36+h,1+h*2,1,0x4a9588);
                    R(x-10,43,21,2,Oak);R(x-9,43,19,1,Sun);
                    if(busy){
                        int lift=phase<2?phase*2:(4-phase)*2;
                        for(int i=0;i<9;i++){
                            int px=x-14+i,py=43-i-lift;
                            R(px,py,2,3,Ink);R(px,py+1,1,1,Honey);
                        }
                        R(x-6,34-lift,3,3,0xff644d);
                    }
                    Disk(x-11,46,6,3,Ink);Disk(x-11,46,5,2,Cream);
                    R(x-15,45,2,2,0xf75d66);R(x-12,44,2,2,0x288ab4);
                    R(x-9,45,2,2,Mint);R(x-12,47,2,1,Honey);
                }else if(role=="research"){
                    Disk(x+1,37,7,8,Ink);Disk(x+1,37,6,7,0x74b0c2);
                    Disk(x,37,4,5,Ink);Disk(x,37,3,4,Teal);
                    for(int i=0;i<5;i++){
                        R(x-7+i,34-2*i,6,4,Ink);R(x-6+i,34-2*i,4,3,0xd6f5ed);
                    }
                    R(x-4,25,7,3,Ink);R(x-3,26,5,1,Mint);
                    Disk(x+4,36,3,3,Ink);Disk(x+4,36,2,2,Cream);if(busy)R(x+3+phase%2,35+phase/2,1,1,Ink);
                    R(x-10,40,12,3,Ink);R(x-9,40,10,1,0xb3f9ed);
                    R(x-7,44,16,4,Ink);R(x-6,45,14,2,0xc0e0d6);
                    R(x-14,39,4,5,Ink);R(x-15,43,6,4,Ink);
                    R(x-13,40,2,4,Cream);R(x-14,44,4,2,0x1ac5ad);
                }else if(role=="writing"){
                    R(x-7,26,15,15,Ink);R(x-6,27,13,13,0xfff9de);
                    for(int i=0;i<5;i++)R(x-5,29+2*i,i%2==0?10:7,1,0x936c68);
                    R(x-10,38,21,4,Ink);R(x-8,39,17,2,0x478c89);
                    R(x-9,42,19,6,Ink);R(x-8,42,17,5,0x61b3a2);
                    R(x-7,42,15,4,Teal);
                    for(int i=-6;i<=6;i+=2){R(x+i,43,1,1,Cream);R(x+i-1,45,1,1,Cream);}
                    R(x-3,46,7,1,Ink);
                    R(x-18,46,8,1,Ink);R(x-17,44,6,2,Cream);R(x-18,43,8,1,0x904c51);
                }else if(role=="media"){
                    R(x-9,29,19,16,Ink);R(x-8,30,17,14,0x746294);
                    R(x-7,31,15,9,Glass);
                    for(int i=0;i<7;i++){
                        int h=(i*3+2+(busy?phase*(i%3+1):0))%7+1;
                        R(x-6+2*i,40-h,1,h,0x76ebbb);R(x-6+2*i,39-h,1,1,0xff697f);
                    }
                    R(x-12,42,22,7,Ink);R(x-11,43,20,5,Plum);
                    for(int i=0;i<5;i++){
                        R(x-4+3*i,43,1,5,Ink);R(x-5+3*i,43+i%4,3,2,i==2?Honey:Cream);
                    }
                    Disk(x-11,44,4,4,Ink);Disk(x-11,44,3,3,0x8966ac);
                    Disk(x-11,44,1,1,Cream);R(x-14,43,2,1,0xfabde2);
                }else{
                    R(x-10,29,21,16,Ink);R(x-9,30,19,14,0xf6d6a8);
                    R(x-8,31,17,11,0x796076);R(x-7,32,15,9,Glass);
                    R(x-9,44,19,3,Ink);R(x-8,44,17,2,0xb99585);R(x-6,45,7,1,Ink);R(x+6,45,1,1,Mint);
                    if(role=="code"){
                        for(int i=0;i<3;i++){
                            R(x-6+i,33+i,2,1,Mint);R(x-6+i,37-i,2,1,Mint);
                        }
                        R(x-1,37,5,1,0x5affbf);
                        if(busy&&phase<2)R(x+5,35,1,3,Cream);
                    }else{
                        R(x-6,33,13,7,0x88bfce);R(x-5,34,10,5,Cream);
                        R(x-5,34,10,1,0x705cc3);R(x-4,36,6,1,Shade);
                        R(x-4,38,4,1,Shade);R(x+3,38,2,2,Ink);
                    }
                    R(x-18,46,15,3,Ink);R(x-17,46,13,2,Cream);
                    for(int i=0;i<6;i++)R(x-16+2*i,47,1,1,Shade);
                }
            }

            private void Cat(int x, int floor)
            {
                int y = floor - 7;
                Disk(x + 1, y + 3, 6, 3, Ink);
                Disk(x + 1, y + 3, 5, 2, Honey);
                R(x - 6, y, 7, 6, Ink);
                R(x - 6, y - 1, 2, 2, Ink);
                R(x - 1, y - 1, 2, 2, Ink);
                R(x - 5, y + 1, 5, 4, Sun);
                R(x - 5, y + 3, 2, 1, Shade);
                R(x - 2, y + 3, 2, 1, Shade);
                R(x + 2, y + 1, 1, 2, Oak);
                R(x + 4, y + 2, 1, 2, Oak);
                R(x - 3, y + 5, 8, 1, Cream);
            }
        }

        // A cat with twin rewind chevrons. Embed native-size frames so the tray
        // and desktop icon do not depend on GDI scaling a single tiny bitmap.
        public static Icon CreateIcon()
        {
            string[] rows = {
                "................",
                "..##........##..",
                ".#aa#......#aa#.",
                ".#apa######apa#.",
                ".#aaaaaaaaaaaa#.",
                "#aa##########aa#",
                "#a###w###w####a#",
                "#a##ww##ww####a#",
                "#a#www#www####a#",
                "#a##ww##ww####a#",
                "#a###w###w####a#",
                "#aa##########aa#",
                ".#aaaaaaaaaaaa#.",
                "..############..",
                "....#tttttt#....",
                ".....######....."
            };
            int[] sizes = { 16, 32, 48, 64 };
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((short)0); writer.Write((short)1); writer.Write((short)sizes.Length);
                int offset = 6 + 16 * sizes.Length;
                foreach (int n in sizes)
                {
                    int length = 40 + n * (n * 4 + 4 * ((n + 31) / 32));
                    writer.Write((byte)n); writer.Write((byte)n); writer.Write((short)0);
                    writer.Write((short)1); writer.Write((short)32);
                    writer.Write(length); writer.Write(offset);
                    offset += length;
                }
                foreach (int n in sizes)
                {
                    writer.Write(40); writer.Write(n); writer.Write(2 * n);
                    writer.Write((short)1); writer.Write((short)32);
                    writer.Write(new byte[24]);
                    int stride = 4 * ((n + 31) / 32);
                    byte[] mask = new byte[n * stride];
                    for (int y = 0; y < n; y++)
                    {
                        for (int x = 0; x < n; x++)
                        {
                            char c = rows[15 - y * 16 / n][x * 16 / n];
                            if (c == '.') mask[y * stride + x / 8] |= (byte)(128 >> (x % 8));
                            uint argb = c == '.' ? 0u : c == '#' ? 0xff25223du : c == 'a' ? 0xffa08af9u :
                                c == 't' ? 0xff52ccaeu : c == 'p' ? 0xfffe998du : 0xfffff3cfu;
                            writer.Write(argb);
                        }
                    }
                    writer.Write(mask);
                }
                writer.Flush();
                stream.Position = 0;
                return new Icon(stream, 32, 32);
            }
        }
    }
}
