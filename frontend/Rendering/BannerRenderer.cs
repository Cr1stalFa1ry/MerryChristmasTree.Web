using MerryChristmasTree.Core;

namespace MerryChristmasTree.Rendering;

public readonly record struct HudHitbox(string ActionId, int StartX, int EndX, int Y);

public static class BannerRenderer
{
    private static readonly List<HudHitbox> _hitboxes = new();
    
    public static string? HitTest(int col, int row)
    {
        foreach (var box in _hitboxes)
        {
            if (row == box.Y && col >= box.StartX && col <= box.EndX)
            {
                return box.ActionId;
            }
        }
        return null;
    }

    private readonly record struct Segment(string Text, string? ActionId, bool IsActive = false, bool IsGap = false);

    public static void RenderBottomHud(
        ScreenBuffer buffer,
        float windOffset,
        float snowDensity,
        bool isPaused,
        bool isMuted,
        bool hasAudio,
        bool isCrtActive,
        bool showHud,
        int hoverCol,
        int hoverRow)
    {
        _hitboxes.Clear();
        if (buffer.Height < 10) return;

        int y = buffer.Height - 1;

        if (!showHud)
        {
            // Minimal clickable restore button in bottom-right corner when HUD is hidden
            const string restoreLabel = "[H]UD";
            int rx = Math.Max(0, buffer.Width - restoreLabel.Length - 1);
            bool hovered = hoverRow == y && hoverCol >= rx && hoverCol < rx + restoreLabel.Length;
            DrawSegment(buffer, rx, y, restoreLabel, hovered, false, "hud");
            return;
        }

        var segments = new List<Segment>();

        if (isPaused)
        {
            segments.Add(new Segment("[PAUSED]", "pause", IsActive: true));
            segments.Add(new Segment(" ", null, IsGap: true));
        }

        if (MathF.Abs(windOffset) > 0.1f)
        {
            string arrow = windOffset > 0 ? "→" : "←";
            segments.Add(new Segment($"Wind:{arrow}{MathF.Abs(windOffset):0.0}", null));
            segments.Add(new Segment(" ", null, IsGap: true));
        }

        if (hasAudio)
        {
            segments.Add(new Segment(isMuted ? "[M]ute:OFF" : "[M]usic:♫", "music", IsActive: !isMuted));
            segments.Add(new Segment(" ", null, IsGap: true));
        }

        segments.Add(new Segment(isPaused ? "[Space]Play" : "[Space]Pause", "pause", IsActive: isPaused));
        segments.Add(new Segment(" ", null, IsGap: true));
        segments.Add(new Segment("[R]eset", "reset"));
        segments.Add(new Segment(" ", null, IsGap: true));
        segments.Add(new Segment("[←]", "wind_left"));
        segments.Add(new Segment("[→]Wind", "wind_right"));
        segments.Add(new Segment(" ", null, IsGap: true));
        segments.Add(new Segment("[+]", "snow_plus"));
        segments.Add(new Segment("[-]Snow", "snow_minus"));
        segments.Add(new Segment(" ", null, IsGap: true));
        segments.Add(new Segment("[C]RT", "crt", IsActive: isCrtActive));
        segments.Add(new Segment(" ", null, IsGap: true));
        segments.Add(new Segment("[F]ull", "fullscreen"));
        segments.Add(new Segment(" ", null, IsGap: true));
        segments.Add(new Segment("[H]ide", "hud"));

        int totalLen = 0;
        foreach (var seg in segments) totalLen += seg.Text.Length;

        // Compact fallback for narrow screens (e.g. mobile portrait)
        if (totalLen > buffer.Width)
        {
            segments.Clear();
            if (hasAudio) segments.Add(new Segment(isMuted ? "[M]ute" : "[M]♫", "music", IsActive: !isMuted));
            segments.Add(new Segment(" ", null, IsGap: true));
            segments.Add(new Segment(isPaused ? "[▶]" : "[⏸]", "pause", IsActive: isPaused));
            segments.Add(new Segment(" ", null, IsGap: true));
            segments.Add(new Segment("[R]", "reset"));
            segments.Add(new Segment(" ", null, IsGap: true));
            segments.Add(new Segment("[←]", "wind_left"));
            segments.Add(new Segment("[→]", "wind_right"));
            segments.Add(new Segment(" ", null, IsGap: true));
            segments.Add(new Segment("[+]", "snow_plus"));
            segments.Add(new Segment("[-]", "snow_minus"));
            segments.Add(new Segment(" ", null, IsGap: true));
            segments.Add(new Segment("[C]", "crt", IsActive: isCrtActive));
            segments.Add(new Segment(" ", null, IsGap: true));
            segments.Add(new Segment("[F]", "fullscreen"));
            segments.Add(new Segment(" ", null, IsGap: true));
            segments.Add(new Segment("[H]", "hud"));

            totalLen = 0;
            foreach (var seg in segments) totalLen += seg.Text.Length;
        }

        int curX = Math.Max(0, (buffer.Width - totalLen) / 2);

        foreach (var seg in segments)
        {
            if (curX >= buffer.Width) break;

            if (seg.IsGap || seg.ActionId == null)
            {
                DrawSegment(buffer, curX, y, seg.Text, false, seg.IsActive, null);
            }
            else
            {
                int endX = Math.Min(buffer.Width - 1, curX + seg.Text.Length - 1);
                bool isHovered = hoverRow == y && hoverCol >= curX && hoverCol <= endX;
                DrawSegment(buffer, curX, y, seg.Text, isHovered, seg.IsActive, seg.ActionId);
            }

            curX += seg.Text.Length;
        }
    }

    private static void DrawSegment(
        ScreenBuffer buffer,
        int startX,
        int y,
        string text,
        bool isHovered,
        bool isActive,
        string? actionId)
    {
        if (actionId != null)
        {
            int endX = Math.Min(buffer.Width - 1, startX + text.Length - 1);
            _hitboxes.Add(new HudHitbox(actionId, startX, endX, y));
        }

        int dimGray = ColorRgb.Pack(135, 155, 175);
        int brightCyan = ColorRgb.Pack(100, 220, 255);
        int musicNoteColor = ColorRgb.Pack(255, 215, 0);
        int activeColor = ColorRgb.Pack(120, 255, 160);
        int pauseColor = ColorRgb.Pack(255, 95, 95);
        int hoverFg = ColorRgb.Pack(255, 255, 255);
        int hoverBg = isHovered ? ColorRgb.Pack(35, 65, 110) : 0;

        for (int i = 0; i < text.Length; i++)
        {
            if (startX + i >= buffer.Width) break;
            char c = text[i];

            int col;
            if (isHovered)
            {
                col = c == '♫' ? musicNoteColor : hoverFg;
            }
            else if (actionId == "pause" && isActive)
            {
                col = pauseColor;
            }
            else if (c == '♫')
            {
                col = musicNoteColor;
            }
            else if (isActive && c is '[' or ']')
            {
                col = activeColor;
            }
            else if (c is '[' or ']')
            {
                col = brightCyan;
            }
            else
            {
                col = isActive ? ColorRgb.Pack(210, 240, 220) : dimGray;
            }

            buffer.TrySetCell(startX + i, y, c, col, 10.0f, hoverBg);
        }
    }

    private const float WishStarCycleDuration = 14.0f;
    private const float WishStarVisibleDuration = 10.0f;

    public static bool IsWishStarActive(float globalTime)
    {
        return (globalTime % WishStarCycleDuration) < WishStarVisibleDuration;
    }

    /// <summary>
    /// Renders many subtle twinkling stars across the night sky behind the tree.
    /// </summary>
    public static void RenderBackgroundStars(ScreenBuffer buffer, Func<float, float> getSurfaceY, float globalTime)
    {
        if (buffer.Width < 20 || buffer.Height < 10) return;

        int starCount = Math.Clamp((buffer.Width * buffer.Height) / 55, 25, 110);
        for (int i = 0; i < starCount; i++)
        {
            uint h = (uint)(i * 2654435761u + 1013904223u);
            h = ((h >> 16) ^ h) * 0x45d9f3b;
            uint h2 = ((h >> 16) ^ h) * 0x45d9f3b;

            int x = (int)(h % (uint)buffer.Width);
            int maxSkyY = Math.Max(2, (int)MathF.Floor(getSurfaceY(x)) - 2);
            int y = (int)(h2 % (uint)maxSkyY);

            float phase = (h & 0xFF) * 0.05f;
            float speed = 1.4f + ((h2 & 0x0F) * 0.18f);
            float twinkle = 0.5f + 0.5f * MathF.Sin(globalTime * speed + phase);
            if (twinkle < 0.18f) continue;

            char glyph = (h & 7) switch
            {
                0 when twinkle > 0.85f => '✦',
                1 or 2 when twinkle > 0.7f => '*',
                3 or 4 => '.',
                _ => '·'
            };

            int bri = (int)(55 + 145 * twinkle);
            int color = (h & 3) switch
            {
                0 => ColorRgb.Pack(bri, (int)(bri * 0.95f), (int)(bri * 0.78f)), // faint warm
                1 => ColorRgb.Pack((int)(bri * 0.82f), (int)(bri * 0.92f), Math.Min(255, bri + 20)), // cool blue
                _ => ColorRgb.Pack(bri, bri, Math.Min(255, bri + 10))
            };

            buffer.TrySetCell(x, y, glyph, color, StarDepth);
        }

        // Additional medium & slightly smaller rayed stars in the sky
        int bigStarCount = Math.Clamp(buffer.Width / 10, 10, 18);
        int centerX = buffer.Width / 2;
        float maxTreeHeight = buffer.Height * 0.75f;
        float maxTreeRadiusX = Math.Min(buffer.Width * 0.36f, maxTreeHeight * 0.92f);
        int treeHalf = Math.Max(8, (int)MathF.Ceiling(maxTreeRadiusX * 0.55f) + 3);

        for (int s = 0; s < bigStarCount; s++)
        {
            uint sh1 = (uint)(s * 1597334677u + 3812015801u);
            sh1 = ((sh1 >> 16) ^ sh1) * 0x45d9f3b;
            uint sh2 = ((sh1 >> 16) ^ sh1) * 0x45d9f3b;

            bool leftSide = (s % 2 == 0);
            int minX = leftSide ? 5 : Math.Min(buffer.Width - 7, centerX + treeHalf);
            int maxX = leftSide ? Math.Max(6, centerX - treeHalf - 5) : buffer.Width - 6;
            if (maxX <= minX) continue;

            int sx = minX + (int)(sh1 % (uint)(maxX - minX + 1));
            int maxSy = Math.Max(6, (int)MathF.Floor(getSurfaceY(sx)) - 5);
            int minSy = 4;
            if (maxSy <= minSy) continue;
            int sy = minSy + (int)(sh2 % (uint)(maxSy - minSy + 1));

            float phase = (sh1 & 0xFF) * 0.04f;
            float twinkle = 0.45f + 0.55f * MathF.Sin(globalTime * (1.8f + (s % 3) * 0.5f) + phase);
            if (twinkle < 0.25f) continue;

            bool isMedium = ((s / 2) % 2 == 0);
            int coreBri = Math.Clamp((int)(140 + 100 * twinkle), 80, 240);
            int rayBri = Math.Clamp((int)(85 + 95 * twinkle), 45, 185);
            int coreCol = (s % 3 == 0)
                ? ColorRgb.Pack(coreBri, (int)(coreBri * 0.95f), (int)(coreBri * 0.80f))
                : ColorRgb.Pack((int)(coreBri * 0.85f), (int)(coreBri * 0.95f), Math.Min(255, coreBri + 15));
            int rayCol = ColorRgb.Pack((int)(rayBri * 0.85f), (int)(rayBri * 0.95f), Math.Min(255, rayBri + 20));

            if (isMedium)
            {
                // Similar size (5x3 rayed star)
                buffer.TrySetCell(sx, sy - 1, '│', rayCol, StarDepth);
                buffer.TrySetCell(sx - 2, sy, '·', rayCol, StarDepth);
                buffer.TrySetCell(sx - 1, sy, '─', rayCol, StarDepth);
                buffer.TrySetCell(sx, sy, twinkle > 0.7f ? '✦' : '+', coreCol, StarDepth);
                buffer.TrySetCell(sx + 1, sy, '─', rayCol, StarDepth);
                buffer.TrySetCell(sx + 2, sy, '·', rayCol, StarDepth);
                buffer.TrySetCell(sx, sy + 1, '│', rayCol, StarDepth);
            }
            else
            {
                // Slightly smaller cross star (3x3)
                buffer.TrySetCell(sx, sy - 1, '·', rayCol, StarDepth);
                buffer.TrySetCell(sx - 1, sy, '-', rayCol, StarDepth);
                buffer.TrySetCell(sx, sy, '*', coreCol, StarDepth);
                buffer.TrySetCell(sx + 1, sy, '-', rayCol, StarDepth);
                buffer.TrySetCell(sx, sy + 1, '·', rayCol, StarDepth);
            }
        }
    }

    /// <summary>
    /// Renders the main interactive icy-cyan star at a random sky position per cycle (active for 10 seconds).
    /// </summary>
    public static void RenderWishTriggers(
        ScreenBuffer buffer,
        bool showWishOffer,
        Func<float, float> getSurfaceY,
        float globalTime,
        int hoverCol,
        int hoverRow,
        float verticalShiftRatio = 0f)
    {
        if (!showWishOffer || buffer.Width < 36 || buffer.Height < 14) return;

        int centerX = buffer.Width / 2;
        float maxTreeHeight = buffer.Height * 0.75f;
        float maxTreeRadiusX = Math.Min(buffer.Width * 0.36f, maxTreeHeight * 0.92f);
        maxTreeHeight = Math.Min(maxTreeHeight, maxTreeRadiusX / 0.92f);
        int treeBaseY = (int)(buffer.Height * (0.85f - verticalShiftRatio)) + 2;
        int starTopY = treeBaseY - (int)Math.Round(maxTreeHeight) - 1;

        int cycleIndex = (int)MathF.Floor(globalTime / WishStarCycleDuration);
        float cycleTime = globalTime % WishStarCycleDuration;
        if (cycleTime >= WishStarVisibleDuration) return;

        // Deterministic pseudo-random sky coordinates per cycle (avoiding tree center and ground)
        uint h1 = (uint)(cycleIndex * 747796405u + 2891336453u);
        h1 = ((h1 >> 16) ^ h1) * 0x45d9f3bu;
        uint h2 = ((h1 >> 16) ^ h1) * 0x45d9f3bu;

        int treeHalf = (int)MathF.Ceiling(maxTreeRadiusX * 0.78f) + 5;
        bool canFitLeft = (centerX - treeHalf - 5) >= 10;
        bool canFitRight = (buffer.Width - 9) - (centerX + treeHalf) >= 2;

        int cx;
        int cy;
        if (canFitLeft || canFitRight)
        {
            bool leftSide = (canFitLeft && canFitRight) ? ((h1 & 1) == 0) : canFitLeft;
            int minX = leftSide ? 8 : Math.Min(buffer.Width - 10, centerX + treeHalf);
            int maxX = leftSide ? Math.Max(9, centerX - treeHalf - 5) : buffer.Width - 9;
            if (maxX <= minX) return;

            cx = minX + (int)(h1 % (uint)(maxX - minX + 1));
            int minY = 5;
            int maxY = Math.Max(minY + 1, (int)MathF.Floor(getSurfaceY(cx)) - 4);
            cy = minY + (int)(h2 % (uint)(maxY - minY + 1));
        }
        else
        {
            // Narrow portrait screen: place the full desktop-sized wish star cleanly in the open sky above the tree
            int minX = 9;
            int maxX = Math.Max(minX + 1, buffer.Width - 10);
            cx = minX + (int)(h1 % (uint)(maxX - minX + 1));

            int minY = Math.Clamp(7, 4, Math.Max(4, buffer.Height - 10));
            int maxY = Math.Max(minY + 1, starTopY - 6);
            if (maxY <= minY)
            {
                maxY = Math.Max(minY + 1, (int)MathF.Floor(getSurfaceY(cx)) - 6);
            }
            cy = minY + (int)(h2 % (uint)(maxY - minY + 1));
        }

        bool isStarHovered = hoverRow >= cy - 2 && hoverRow <= cy + 2 &&
                             hoverCol >= cx - 5 && hoverCol <= cx + 5;

        for (int r = cy - 3; r <= cy + 3; r++)
        {
            _hitboxes.Add(new HudHitbox("wish_open", cx - 5, cx + 5, r));
        }

        float twinkle = 0.86f + 0.14f * MathF.Sin(globalTime * 5.0f);
        float edgeFade = Math.Clamp(Math.Min(cycleTime, WishStarVisibleDuration - cycleTime) / 0.45f, 0.35f, 1.0f);
        float sf = (isStarHovered ? 1.35f : 1.18f) * edgeFade;

        // 1. Bright soft-white halo with subtle icy-blue tint
        const int haloRx = 7;
        const int haloRy = 3;
        for (int dy = -haloRy; dy <= haloRy; dy++)
        {
            int py = cy + dy;
            if (py < 0 || py >= buffer.Height) continue;

            for (int dx = -haloRx; dx <= haloRx; dx++)
            {
                int px = cx + dx;
                if (px < 0 || px >= buffer.Width) continue;

                float normDist = MathF.Sqrt((dx / (float)haloRx) * (dx / (float)haloRx) + (dy / (float)haloRy) * (dy / (float)haloRy));
                if (normDist >= 1.0f) continue;

                float falloff = MathF.Pow(1.0f - normDist, 1.2f) * twinkle * sf;
                if (falloff < 0.06f) continue;

                int rCol = Math.Clamp((int)(205 * falloff), 50, 240);
                int gCol = Math.Clamp((int)(228 * MathF.Pow(falloff, 0.9f)), 72, 248);
                int bCol = Math.Clamp((int)(252 * MathF.Pow(falloff, 0.8f)), 100, 255);

                char haloChar = falloff switch
                {
                    > 0.68f => '✦',
                    > 0.50f => '*',
                    > 0.34f => '+',
                    > 0.20f => ':',
                    > 0.12f => '.',
                    _ => '·'
                };
                buffer.TrySetCell(px, py, haloChar, ColorRgb.Pack(rCol, gCol, bCol), 3.6f);
            }
        }

        // 2. Horizontal rays ("════────····")
        int horizLen = 7;
        for (int dir = -1; dir <= 1; dir += 2)
        {
            for (int step = 2; step <= horizLen; step++)
            {
                int px = cx + dir * step;
                if (px < 0 || px >= buffer.Width) continue;

                float t = 1.0f - (step - 1f) / horizLen;
                float fade = MathF.Pow(Math.Clamp(t, 0f, 1f), 1.05f) * twinkle * sf;
                char rayChar = t > 0.65f ? '═' : (t > 0.35f ? '─' : (t > 0.15f ? '-' : '·'));
                int rayColor = ColorRgb.Pack(
                    Math.Clamp((int)(215 * fade), 75, 248),
                    Math.Clamp((int)(236 * fade), 98, 252),
                    Math.Clamp((int)(255 * fade), 125, 255));
                buffer.TrySetCell(px, cy, rayChar, rayColor, 3.8f);
            }
        }

        // 3. Vertical rays ("║│|·")
        int vertLen = 3;
        for (int dir = -1; dir <= 1; dir += 2)
        {
            for (int step = 1; step <= vertLen; step++)
            {
                int py = cy + dir * step;
                if (py < 0 || py >= buffer.Height) continue;

                float t = 1.0f - (step - 0.5f) / vertLen;
                float fade = MathF.Pow(Math.Clamp(t, 0f, 1f), 1.05f) * twinkle * sf;
                char rayChar = t > 0.65f ? '║' : (t > 0.35f ? '│' : '·');
                int rayColor = ColorRgb.Pack(
                    Math.Clamp((int)(215 * fade), 75, 248),
                    Math.Clamp((int)(236 * fade), 98, 252),
                    Math.Clamp((int)(255 * fade), 125, 255));
                buffer.TrySetCell(cx, py, rayChar, rayColor, 3.8f);
            }
        }

        // 4. Diagonal rays ("\/·")
        for (int step = 1; step <= 2; step++)
        {
            float t = step == 1 ? 0.96f : 0.58f;
            float fade = t * twinkle * sf;
            int diagColor = ColorRgb.Pack(
                Math.Clamp((int)(205 * fade), 70, 240),
                Math.Clamp((int)(228 * fade), 92, 248),
                Math.Clamp((int)(252 * fade), 118, 255));
            char cMain = step == 1 ? '\\' : '·';
            char cAnti = step == 1 ? '/' : '·';

            buffer.TrySetCell(cx - step * 2, cy - step, cMain, diagColor, 3.7f);
            buffer.TrySetCell(cx + step * 2, cy - step, cAnti, diagColor, 3.7f);
            buffer.TrySetCell(cx - step * 2, cy + step, cAnti, diagColor, 3.7f);
            buffer.TrySetCell(cx + step * 2, cy + step, cMain, diagColor, 3.7f);
        }

        // 5. Luminous icy-white star core
        int coreColor = ColorRgb.Pack(255, 255, 255);
        int coreGlowBg = isStarHovered
            ? ColorRgb.Pack(68, 108, 152)
            : ColorRgb.Pack(Math.Clamp((int)(42 * sf), 22, 65), Math.Clamp((int)(68 * sf), 36, 100), Math.Clamp((int)(102 * sf), 52, 138));
        buffer.TrySetCell(cx - 1, cy, '─', ColorRgb.Pack(228, 242, 255), 4.0f, coreGlowBg);
        buffer.TrySetCell(cx, cy, twinkle > 0.85f ? '★' : '✦', coreColor, 4.1f, coreGlowBg);
        buffer.TrySetCell(cx + 1, cy, '─', ColorRgb.Pack(228, 242, 255), 4.0f, coreGlowBg);
    }

    /// <summary>
    /// Renders ASCII window controls ([×] [−] [+]) when maximized and local-timezone New Year countdown on the top-left.
    /// </summary>
    public static void RenderTopLeftControlsAndCountdown(
        ScreenBuffer buffer,
        float globalTime,
        int hoverCol,
        int hoverRow,
        bool isTreeWindowed)
    {
        if (buffer.Width < 24 || buffer.Height < 10) return;

        const int btnY = 1;
        int curX = 2;

        if (!isTreeWindowed)
        {
            // 1. Three ASCII window buttons on top-left (y = 1) when maximized inside browser
            var buttons = new (string Label, string ActionId, int BaseColor, int HoverColor)[]
            {
                ("[×]", "session_close", ColorRgb.Pack(235, 95, 105), ColorRgb.Pack(255, 135, 145)),
                ("[−]", "tree_minimize", ColorRgb.Pack(245, 195, 85), ColorRgb.Pack(255, 225, 130)),
                ("[+]", "fullscreen",    ColorRgb.Pack(95, 210, 140), ColorRgb.Pack(140, 245, 175))
            };

            foreach (var btn in buttons)
            {
                int endX = curX + btn.Label.Length - 1;
                _hitboxes.Add(new HudHitbox(btn.ActionId, curX, endX, btnY));

                bool hovered = hoverRow == btnY && hoverCol >= curX && hoverCol <= endX;
                int bg = hovered ? ColorRgb.Pack(34, 46, 72) : 0;
                int bracketCol = hovered ? ColorRgb.Pack(220, 240, 255) : ColorRgb.Pack(100, 165, 200);
                int symCol = hovered ? btn.HoverColor : btn.BaseColor;

                for (int i = 0; i < btn.Label.Length; i++)
                {
                    char c = btn.Label[i];
                    int fg = (c is '[' or ']') ? bracketCol : symCol;
                    buffer.TrySetCell(curX + i, btnY, c, fg, 10.0f, bg);
                }

                curX += btn.Label.Length + 1;
            }
        }

        // 2. Countdown on row y = 1 (at x = 2 when windowed, or to the right of buttons when maximized)
        DateTime now = DateTime.Now;
        bool isNewYearWeek = now.Month == 1 && now.Day <= 7;

        string text;
        if (isNewYearWeek)
        {
            text = $"С НОВЫМ {now.Year} ГОДОМ!";
        }
        else
        {
            DateTime target = new DateTime(now.Year + 1, 1, 1, 0, 0, 0, DateTimeKind.Local);
            TimeSpan left = target - now;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            text = $"{(int)left.TotalDays}д {left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
        }

        int timeX = isTreeWindowed ? 2 : curX + 1;
        float pulse = 0.5f + 0.5f * MathF.Sin(globalTime * 2.4f);
        int timeColor = isNewYearWeek
            ? ColorRgb.Pack(255, (int)(205 + 50 * pulse), 85)
            : ColorRgb.Pack((int)(185 + 50 * pulse), (int)(225 + 30 * pulse), 255);

        for (int i = 0; i < text.Length; i++)
        {
            buffer.TrySetCell(timeX + i, btnY, text[i], timeColor, 10.0f);
        }
    }

    private static readonly Dictionary<char, string[]> BigFont = new()
    {
        ['A'] = new[] { " ███ ", "█   █", "█████", "█   █", "█   █" },
        ['C'] = new[] { " ████", "█    ", "█    ", "█    ", " ████" },
        ['E'] = new[] { "█████", "█    ", "████ ", "█    ", "█████" },
        ['H'] = new[] { "█   █", "█   █", "█████", "█   █", "█   █" },
        ['I'] = new[] { "███", " █ ", " █ ", " █ ", "███" },
        ['M'] = new[] { "█   █", "██ ██", "█ █ █", "█   █", "█   █" },
        ['N'] = new[] { "█   █", "██  █", "█ █ █", "█  ██", "█   █" },
        ['P'] = new[] { "████ ", "█   █", "████ ", "█    ", "█    " },
        ['R'] = new[] { "████ ", "█   █", "████ ", "█  █ ", "█   █" },
        ['S'] = new[] { " ████", "█    ", " ███ ", "    █", "████ " },
        ['T'] = new[] { "█████", "  █  ", "  █  ", "  █  ", "  █  " },
        ['W'] = new[] { "█   █", "█   █", "█ █ █", "██ ██", "█   █" },
        ['Y'] = new[] { "█   █", " █ █ ", "  █  ", "  █  ", "  █  " },
        ['&'] = new[] { " ██  ", "█  █ ", " ██  ", "█  █ ", " ██ █" },
        ['!'] = new[] { "█", "█", "█", " ", "█" },
        ['★'] = new[] { "  ★  ", " ★★★ ", "★★★★★", " ★★★ ", "★   ★" },
        [' '] = new[] { "   ", "   ", "   ", "   ", "   " }
    };

    private static readonly string[] MarqueeRows = BuildBigTextRows("HAPPY NEW YEAR");

    private static string[] BuildBigTextRows(string text)
    {
        var builders = new System.Text.StringBuilder[5];
        for (int r = 0; r < 5; r++) builders[r] = new System.Text.StringBuilder();

        for (int i = 0; i < text.Length; i++)
        {
            char ch = char.ToUpperInvariant(text[i]);
            if (!BigFont.TryGetValue(ch, out var glyph))
            {
                glyph = BigFont[' '];
            }

            for (int r = 0; r < 5; r++)
            {
                if (i > 0) builders[r].Append(' ');
                builders[r].Append(glyph[r]);
            }
        }

        return new[]
        {
            builders[0].ToString(),
            builders[1].ToString(),
            builders[2].ToString(),
            builders[3].ToString(),
            builders[4].ToString()
        };
    }

    public const float MessageDepth = -10.0f;
    public const float StarDepth = -450.0f;

    /// <summary>
    /// Renders a large 5-row festive marquee moving left-to-right behind the tree.
    /// </summary>
    public static void RenderScrollingMessage(ScreenBuffer buffer, float globalTime, bool showBanner)
    {
        if (!showBanner || buffer.Height < 18 || buffer.Width < 20) return;

        const float speed = 15.0f;
        int textWidth = MarqueeRows[0].Length;
        int baseY = Math.Clamp((int)(buffer.Height * 0.18f), 2, Math.Max(2, buffer.Height - 10));

        int totalSpan = buffer.Width + textWidth;
        int startX = (int)MathF.Floor((globalTime * speed) % totalSpan) - textWidth;

        for (int row = 0; row < 5; row++)
        {
            int y = baseY + row;
            if ((uint)y >= (uint)buffer.Height) continue;

            string line = MarqueeRows[row];
            for (int i = 0; i < line.Length; i++)
            {
                int x = startX + i;
                if ((uint)x >= (uint)buffer.Width) continue;

                char c = line[i];
                if (c == ' ') continue;

                int color;
                if (c == '★')
                {
                    float pulse = 0.65f + 0.35f * MathF.Sin(globalTime * 4.5f + i * 0.3f);
                    color = ColorRgb.Pack(255, (int)(205 + 45 * pulse), (int)(40 * pulse));
                }
                else
                {
                    float wave = 0.5f + 0.5f * MathF.Sin(globalTime * 2.8f - i * 0.12f + row * 0.4f);
                    int r = (int)(225 + 30 * wave);
                    int g = (int)(180 + 55 * wave);
                    int b = (int)(95 + 75 * wave);
                    color = ColorRgb.Pack(r, g, b);
                }

                // Depth -10 ensures the tree (-1..+1) and star (+4) draw over this message,
                // while SnowSimulation skips cells at MessageDepth so snowflakes never overlap the text.
                buffer.TrySetCell(x, y, c, color, MessageDepth);
            }
        }
    }

    private static readonly Dictionary<char, string[]> SleighFont3x = new()
    {
        // English A-Z
        ['A'] = new[] { "▄█▄", "█▀█", "█ █" },
        ['B'] = new[] { "██▄", "█▀▄", "██▀" },
        ['C'] = new[] { "▄██", "█  ", "▀██" },
        ['D'] = new[] { "██▄", "█ █", "██▀" },
        ['E'] = new[] { "███", "██▄", "███" },
        ['F'] = new[] { "███", "██▄", "█  " },
        ['G'] = new[] { "▄██", "█ █", "▀██" },
        ['H'] = new[] { "█ █", "███", "█ █" },
        ['I'] = new[] { "███", " █ ", "███" },
        ['J'] = new[] { "  █", "  █", "██▀" },
        ['K'] = new[] { "█ █", "██ ", "█ █" },
        ['L'] = new[] { "█  ", "█  ", "███" },
        ['M'] = new[] { "█   █", "██▄██", "█ ▀ █" },
        ['N'] = new[] { "█  █", "██▄█", "█ ▀█" },
        ['O'] = new[] { "▄█▄", "█ █", "▀█▀" },
        ['P'] = new[] { "██▄", "██▀", "█  " },
        ['Q'] = new[] { "▄█▄ ", "█ █ ", "▀██▄" },
        ['R'] = new[] { "██▄", "██▀", "█ █" },
        ['S'] = new[] { "▄██", "▀▄ ", "██▀" },
        ['T'] = new[] { "███", " █ ", " █ " },
        ['U'] = new[] { "█ █", "█ █", "▀█▀" },
        ['V'] = new[] { "█ █", "█ █", " ▀ " },
        ['W'] = new[] { "█ ▄ █", "█ █ █", " ▀ ▀ " },
        ['X'] = new[] { "█ █", " ▀▄", "█ █" },
        ['Y'] = new[] { "█ █", " ▀█", "  █" },
        ['Z'] = new[] { "███", " ▄▀", "███" },

        // Russian А-Я + Ё
        ['А'] = new[] { "▄█▄", "█▀█", "█ █" },
        ['Б'] = new[] { "███", "█▄ ", "███" },
        ['В'] = new[] { "██▄", "█▀▄", "██▀" },
        ['Г'] = new[] { "███", "█  ", "█  " },
        ['Д'] = new[] { " ███ ", " █ █ ", "█▀▀▀█" },
        ['Е'] = new[] { "███", "██▄", "███" },
        ['Ё'] = new[] { "▀█▀", "██▄", "███" },
        ['Ж'] = new[] { "█ █ █", " ▀█▀ ", "█ █ █" },
        ['З'] = new[] { "██▄", " ▄▀", "██▀" },
        ['И'] = new[] { "█  █", "█▄▀█", "█  █" },
        ['Й'] = new[] { "█▀█", "█▄█", "█ █" },
        ['К'] = new[] { "█ █", "██ ", "█ █" },
        ['Л'] = new[] { "▄██", "█ █", "█ █" },
        ['М'] = new[] { "█   █", "██▄██", "█ ▀ █" },
        ['Н'] = new[] { "█ █", "███", "█ █" },
        ['О'] = new[] { "▄█▄", "█ █", "▀█▀" },
        ['П'] = new[] { "███", "█ █", "█ █" },
        ['Р'] = new[] { "██▄", "██▀", "█  " },
        ['С'] = new[] { "▄██", "█  ", "▀██" },
        ['Т'] = new[] { "███", " █ ", " █ " },
        ['У'] = new[] { "█ █", "▀██", "▄▄█" },
        ['Ф'] = new[] { " ▄█▄ ", "█ █ █", " ▀█▀ " },
        ['Х'] = new[] { "█ █", " ▀▄", "█ █" },
        ['Ц'] = new[] { "█  █ ", "█  █ ", "████▄" },
        ['Ч'] = new[] { "█ █", "▀██", "  █" },
        ['Ш'] = new[] { "█ █ █", "█ █ █", "█████" },
        ['Щ'] = new[] { "█ █ █ ", "█ █ █ ", "█████▄" },
        ['Ъ'] = new[] { "▀█  ", " ██▄", " ██▀" },
        ['Ы'] = new[] { "█  █", "██▄█", "██ █" },
        ['Ь'] = new[] { "█  ", "██▄", "██▀" },
        ['Э'] = new[] { "██▄", " ▄█", "██▀" },
        ['Ю'] = new[] { "█ ███", "███ █", "█ ███" },
        ['Я'] = new[] { "▄██", "▀██", "█ █" },

        // Digits & punctuation
        ['0'] = new[] { "▄█▄", "█ █", "▀█▀" },
        ['1'] = new[] { "▄█ ", " █ ", "███" },
        ['2'] = new[] { "██▄", "▄█▀", "███" },
        ['3'] = new[] { "██▄", " ▄█", "██▀" },
        ['4'] = new[] { "█ █", "▀██", "  █" },
        ['5'] = new[] { "███", "▀▄ ", "██▀" },
        ['6'] = new[] { "▄██", "█▀▄", "▀█▀" },
        ['7'] = new[] { "███", "  █", "  █" },
        ['8'] = new[] { "▄█▄", "█▀█", "▀█▀" },
        ['9'] = new[] { "▄█▄", "▀██", "▄▄▀" },
        ['!'] = new[] { "█", "█", "▄" },
        ['?'] = new[] { "██▄", " ▄▀", " ▄ " },
        ['.'] = new[] { " ", " ", "▄" },
        [','] = new[] { " ", " ", "▀" },
        ['-'] = new[] { "   ", "▀▀▀", "   " },
        ['+'] = new[] { " ▄ ", "▀█▀", "   " },
        ['★'] = new[] { " ★ ", "★★★", "★ ★" },
        [' '] = new[] { "  ", "  ", "  " }
    };

    private static string[] BuildWish3xRows(string text)
    {
        var b0 = new System.Text.StringBuilder();
        var b1 = new System.Text.StringBuilder();
        var b2 = new System.Text.StringBuilder();

        for (int i = 0; i < text.Length; i++)
        {
            char ch = char.ToUpperInvariant(text[i]);
            if (!SleighFont3x.TryGetValue(ch, out var glyph))
            {
                glyph = ch == ' '
                    ? SleighFont3x[' ']
                    : new[] { " ", ch.ToString(), " " };
            }

            if (i > 0)
            {
                b0.Append(' ');
                b1.Append(' ');
                b2.Append(' ');
            }

            b0.Append(glyph[0]);
            b1.Append(glyph[1]);
            b2.Append(glyph[2]);
        }

        return new[] { b0.ToString(), b1.ToString(), b2.ToString() };
    }

    /// <summary>
    /// Renders Santa Claus on his sleigh with animated galloping reindeer flying left-to-right, towing a 3-row wish behind.
    /// Returns true when Santa has completed a pass across the screen.
    /// </summary>
    public static bool RenderSantaSleighWithWish(ScreenBuffer buffer, float globalTime, float wishSubmittedAt, string? customWish)
    {
        if (string.IsNullOrWhiteSpace(customWish) || buffer.Height < 15 || buffer.Width < 25)
            return false;

        string[] wishRows = BuildWish3xRows(customWish.Trim());
        string wishPad = new string(' ', wishRows[1].Length);

        float elapsed = wishSubmittedAt >= 0f ? MathF.Max(0f, globalTime - wishSubmittedAt) : globalTime;
        int animStep = (int)MathF.Floor(elapsed * 8.0f);

        string rope = (animStep % 2 == 0) ? " ~-~-~ " : " -~-~- ";
        char pom = (animStep % 4) switch { 0 => '✦', 1 => '*', 2 => '°', _ => '*' };
        char bagSpark = (animStep % 3 == 0) ? 'o' : '.';
        string santaLean = (animStep % 4) switch { 0 => "/_\\", 1 => "/_|", 2 => "/_>", _ => "/_|" };
        string scarf = (animStep % 2 == 0) ? "~" : "-";

        string reinA = (animStep % 2 == 0) ? "=======" : "=-=-=-=";
        string reinB = ((animStep + 1) % 2 == 0) ? "=======" : "=-=-=-=";
        char tailA = (animStep % 3 == 0) ? '*' : (animStep % 3 == 1 ? '~' : '≈');
        char tailB = ((animStep + 1) % 3 == 0) ? '*' : ((animStep + 1) % 3 == 1 ? '~' : '≈');

        string antlerA = (animStep % 4 == 1) ? "\\|." : "\\|/";
        string antlerB = ((animStep + 2) % 4 == 1) ? "\\|." : "\\|/";

        string[] legFrames = { "//  \\\\", "||  ||", "\\\\  //", " /\\/\\ " };
        string legsA = legFrames[animStep % legFrames.Length];
        string legsB = legFrames[(animStep + 2) % legFrames.Length];

        string runnerGlide = (animStep % 3) switch
        {
            0 => "        '---===---'",
            1 => "        '------==-'",
            _ => "        '===------'"
        };

        string sleigh0 = $"         _{bagSpark}-.{bagSpark}  {pom}            {antlerA}           {antlerB}";
        string sleigh1 = $"       {scarf}/     \\{santaLean}          _(o)>         _(o)>";
        string sleigh2 = $"{rope}|_____|___\\{reinA}{tailA}(____){reinB}{tailB}(____)";
        string sleigh3 = $"        \\_________/        {legsA}       {legsB}  ";
        string sleigh4 = runnerGlide;

        string row0 = $"{wishPad}{sleigh0}";
        string row1 = $"{wishRows[0]}{sleigh1}";
        string row2 = $"{wishRows[1]}{sleigh2}";
        string row3 = $"{wishRows[2]}{sleigh3}";
        string row4 = $"{wishPad}{sleigh4}";

        int totalWidth = row2.Length;
        const float speed = 10.5f;

        int totalSpan = buffer.Width + totalWidth + 8;
        if (elapsed * speed >= totalSpan)
        {
            return true;
        }

        int startX = (int)MathF.Floor(elapsed * speed) - totalWidth;
        int baseY = Math.Clamp((int)(buffer.Height * 0.06f), 3, Math.Max(3, buffer.Height - 10));

        int wishEndX = wishRows[1].Length;
        int ropeEndX = wishEndX + 7;    // " ~-~-~ "
        int sleighEndX = wishEndX + 21; // sleigh hull + Santa

        string[] rows = { row0, row1, row2, row3, row4 };
        for (int r = 0; r < rows.Length; r++)
        {
            int y = baseY + r;
            if ((uint)y >= (uint)buffer.Height) continue;

            string line = rows[r];
            for (int i = 0; i < line.Length; i++)
            {
                int x = startX + i;
                if ((uint)x >= (uint)buffer.Width) continue;

                char c = line[i];
                if (c == ' ') continue;

                int color;
                if (i < wishEndX)
                {
                    float wave = 0.5f + 0.5f * MathF.Sin(globalTime * 2.6f - i * 0.14f);
                    color = ColorRgb.Pack((int)(180 + 75 * wave), (int)(225 + 30 * wave), 255);
                }
                else if (i < ropeEndX)
                {
                    color = ColorRgb.Pack(255, 215, 0);
                }
                else if (i < sleighEndX)
                {
                    if (c is '*' or '✦' or '°' or '·') color = ColorRgb.Pack(255, 255, 255);
                    else if (r == 4 || c is '=' or '-') color = ColorRgb.Pack(255, 215, 0);
                    else color = ColorRgb.Pack(235, 65, 75);
                }
                else
                {
                    if (c is '=' or '-')
                    {
                        color = ColorRgb.Pack(255, 215, 0);
                    }
                    else if (r == 0)
                    {
                        color = ColorRgb.Pack(225, 190, 120);
                    }
                    else
                    {
                        bool isRudolphNose = (r == 1 && i >= line.Length - 4 && c == 'o');
                        if (isRudolphNose)
                        {
                            float noseGlow = 0.5f + 0.5f * MathF.Sin(globalTime * 8.0f);
                            color = ColorRgb.Pack(255, (int)(35 + 45 * noseGlow), (int)(45 + 45 * noseGlow));
                        }
                        else
                        {
                            color = ColorRgb.Pack(200, 145, 90);
                        }
                    }
                }

                buffer.TrySetCell(x, y, c, color, 4.5f);
            }
        }

        return false;
    }
}
