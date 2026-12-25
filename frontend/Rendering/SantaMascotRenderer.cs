using MerryChristmasTree.Core;

namespace MerryChristmasTree.Rendering;

/// <summary>
/// Renders a cheerful, animated jumping Santa Claus mascot on the snowdrift beside the tree.
/// Clicking Santa makes him share the legend of the special wish star in a framed speech bubble.
/// </summary>
public static class SantaMascotRenderer
{
    private const float MascotFrontDepth = 4.5f;
    private const float MascotBackDepth = -2.2f;
    private const float BubbleDepth = 9.0f;
    private const float SquatDuration = 0.16f;
    private const float JumpDuration = 0.82f;
    private const float LandDuration = 0.24f;
    private const float LegendHoldAfterTyping = 9.0f;
    private const float LegendCharsPerSecond = 44.0f;
    private const float WalkSpeedColsPerSec = 7.2f;
    private const float MobileWalkSpeedColsPerSec = 5.4f;

    private static readonly Random Rand = new();

    private static readonly string[] IdleGreetings =
    {
        "С наступающим!",
        "Хорошо себя вёл?",
        "Как настроение?",
        "Загадай желание!",
        "Волшебства!",
        "Ура, праздник!"
    };

    private static readonly (string Text, bool Highlight)[] StarLegendLines =
    {
        ("Порой в ночном небе мелькает", false),
        ("особая путеводная звезда...", true),
        ("Успей поймать её и нажать —", false),
        ("и загадай заветное желание", true),
        ("на этот Новый год!", false)
    };

    private enum IdleMove
    {
        None,
        WaveLeft,
        LookAround,
        StepDance,
        Cheer
    }

    private static int _hitMinX = -1;
    private static int _hitMaxX = -1;
    private static int _hitMinY = -1;
    private static int _hitMaxY = -1;

    private static bool _initialized = false;
    private static float _lastGlobalTime = 0f;

    // Random jump schedule
    private static float _nextJumpAt = 5.0f;
    private static float _jumpStartTime = -100f;

    // Idle phrase schedule (only shown while standing, never during jump or legend)
    private static float _phraseStartTime = 1.2f;
    private static float _phraseEndTime = 3.6f;
    private static int _phraseIndex = 0;
    private static bool _phraseWaves = false;

    // Legend speech bubble state (triggered on click)
    private static bool _isTellingLegend = false;
    private static float _legendStartTime = -100f;
    private static float _legendEndTime = -100f;
    private static int _legendBoxMinX = -1;
    private static int _legendBoxMaxX = -1;
    private static int _legendBoxMinY = -1;
    private static int _legendBoxMaxY = -1;

    // Extra playful idle animations (look around, step dance, cheer, left wave)
    private static IdleMove _idleMove = IdleMove.None;
    private static float _moveStartTime = -100f;
    private static float _moveEndTime = -100f;
    private static float _nextMoveAt = 3.5f;

    // Desktop 3D elliptical stroll around the tree:
    // Stops sit cleanly on the open right (0) and left (PI) slopes so Santa never stands on the tree or gifts.
    private static readonly float[] VisibleStops =
    {
        0f,
        MathF.PI
    };
    private static float _orbitAngle = 0f;
    private static int _stopIndex = 0;
    private static float _walkStartAngle = 0f;
    private static float _walkEndAngle = 0f;
    private static int _walkAngDir = 1;
    private static int _walkDir = -1;
    private static float _nextWalkAt = 12.0f;
    private static bool _isWalking = false;
    private static float _stopSquatUntil = -100f;
    // Mobile foreground left-right stroll (-1 = left edge, +1 = right edge, always in front of tree)
    private static float _mobileWalkPos = 1.0f;
    private static float _mobileWalkTarget = 1.0f;

    private static int GetLegendTotalChars()
    {
        int sum = 0;
        for (int i = 0; i < StarLegendLines.Length; i++)
        {
            sum += StarLegendLines[i].Text.Length;
        }
        return sum;
    }

    public static bool HitTest(int col, int row)
    {
        if (_hitMaxX >= _hitMinX && col >= _hitMinX && col <= _hitMaxX && row >= _hitMinY && row <= _hitMaxY)
            return true;
        if (_isTellingLegend && _legendBoxMaxX >= _legendBoxMinX
            && col >= _legendBoxMinX && col <= _legendBoxMaxX
            && row >= _legendBoxMinY && row <= _legendBoxMaxY)
            return true;
        return false;
    }

    public static void ToggleLegend(float globalTime)
    {
        if (_isTellingLegend && globalTime < _legendEndTime)
        {
            // Close immediately on a second click
            _isTellingLegend = false;
            _legendBoxMaxX = _legendBoxMinX - 1;
            _phraseStartTime = globalTime + RandRange(2.0f, 3.8f);
            _phraseEndTime = _phraseStartTime + 2.6f;
            _nextJumpAt = globalTime + RandRange(4.0f, 9.0f);
            return;
        }

        _isTellingLegend = true;
        _legendStartTime = globalTime;
        float typingDuration = GetLegendTotalChars() / LegendCharsPerSecond;
        _legendEndTime = globalTime + typingDuration + LegendHoldAfterTyping;
        // Never interrupt the story with a jump or idle phrase
        _jumpStartTime = -100f;
        _nextJumpAt = _legendEndTime + RandRange(1.8f, 3.5f);
        _phraseStartTime = _legendEndTime + RandRange(2.0f, 4.0f);
        _phraseEndTime = _phraseStartTime + 2.6f;
    }

    private static bool IsBehindTreeSilhouette(int x, int y, int centerX, int treeBaseY, float maxTreeHeight, float maxTreeRadiusX)
    {
        float h = (treeBaseY - y) / Math.Max(1f, maxTreeHeight);
        if (h < -0.02f || h > 1.02f) return false;
        if (h < 0.08f)
        {
            return MathF.Abs(x - centerX) <= maxTreeRadiusX * 0.42f;
        }
        float rawCone = MathF.Max(0f, 1.0f - (h - 0.08f) / 0.92f);
        float cone = 0.16f + 0.84f * MathF.Pow(rawCone, 0.85f);
        float halfW = maxTreeRadiusX * cone * 0.92f;
        return MathF.Abs(x - centerX) <= halfW;
    }

    private static float RandRange(float min, float max) => min + Rand.NextSingle() * (max - min);

    private static void ResetTimers(float globalTime)
    {
        _initialized = true;
        _lastGlobalTime = globalTime;
        _jumpStartTime = -100f;
        _nextJumpAt = globalTime + RandRange(4.5f, 9.5f);
        _phraseStartTime = globalTime + 1.0f;
        _phraseEndTime = _phraseStartTime + 2.6f;
        _phraseIndex = Rand.Next(IdleGreetings.Length);
        _phraseWaves = false;
        _isTellingLegend = false;
        _legendStartTime = -100f;
        _legendEndTime = -100f;
        _legendBoxMaxX = _legendBoxMinX - 1;
        _idleMove = IdleMove.None;
        _moveStartTime = -100f;
        _moveEndTime = -100f;
        _nextMoveAt = globalTime + RandRange(2.8f, 5.2f);
        _orbitAngle = 0f;
        _stopIndex = 0;
        _walkStartAngle = 0f;
        _walkEndAngle = 0f;
        _walkAngDir = 1;
        _walkDir = -1;
        _nextWalkAt = globalTime + RandRange(8.0f, 14.0f);
        _isWalking = false;
        _stopSquatUntil = -100f;
        _mobileWalkPos = 1.0f;
        _mobileWalkTarget = 1.0f;
    }

    public static void Render(
        ScreenBuffer buffer,
        Func<float, float> getSurfaceY,
        float globalTime,
        int hoverCol,
        int hoverRow,
        bool isMobileMode)
    {
        int width = buffer.Width;
        int height = buffer.Height;

        if (width < 34 || height < 18)
        {
            _hitMinX = _hitMinY = 0;
            _hitMaxX = _hitMaxY = -1;
            return;
        }

        if (!_initialized || globalTime < _lastGlobalTime)
        {
            ResetTimers(globalTime);
        }
        float dt = Math.Clamp(globalTime - _lastGlobalTime, 0f, 0.1f);
        _lastGlobalTime = globalTime;

        int centerX = width / 2;
        float maxTreeHeight = height * 0.75f;
        float maxTreeRadiusX = Math.Min(width * 0.36f, maxTreeHeight * 0.92f);
        maxTreeHeight = Math.Min(maxTreeHeight, maxTreeRadiusX / 0.92f);
        int treeBaseY = (int)(height * 0.85f) + 2;
        bool compact = isMobileMode || width < 76;

        int cx;
        int groundY;
        float maxJumpRows;
        float mascotDepth = MascotFrontDepth;
        bool isBehindTree = false;
        bool isDeepBehindTree = false;

        // Pre-compute hover state using the previous frame's hitbox so hover reaction feels instant
        bool isHovered = HitTest(hoverCol, hoverRow);

        // Expire legend cleanly once its hold timer finishes
        if (_isTellingLegend && globalTime >= _legendEndTime)
        {
            _isTellingLegend = false;
            _legendBoxMaxX = _legendBoxMinX - 1;
        }

        if (compact)
        {
            // Mobile / narrow screens: stroll left <-> right in front of the tree, safely above the dock buttons
            float leftEdge = 7f;
            float rightEdge = Math.Max(leftEdge + 1f, width - 8f);
            float span = Math.Max(1f, rightEdge - leftEdge);

            float activeJumpDur = SquatDuration + JumpDuration + LandDuration;
            bool busyJumping = !_isTellingLegend && (globalTime - _jumpStartTime) >= 0f && (globalTime - _jumpStartTime) < activeJumpDur;
            bool busyPhrase = !_isTellingLegend && !busyJumping && globalTime >= _phraseStartTime && globalTime < _phraseEndTime;
            bool busyMove = !_isTellingLegend && !busyJumping && globalTime >= _moveStartTime && globalTime < _moveEndTime;

            if (!_isWalking && !_isTellingLegend && !isHovered && !busyJumping && !busyPhrase && !busyMove && globalTime >= _nextWalkAt)
            {
                _mobileWalkTarget = _mobileWalkPos > 0f ? -1.0f : 1.0f;
                _walkDir = _mobileWalkTarget > _mobileWalkPos ? 1 : -1;
                _isWalking = true;
            }

            if (_isWalking && !_isTellingLegend && !isHovered)
            {
                float stepNorm = (MobileWalkSpeedColsPerSec * dt * 2f) / span;
                float diff = _mobileWalkTarget - _mobileWalkPos;
                if (MathF.Abs(diff) <= stepNorm)
                {
                    _mobileWalkPos = _mobileWalkTarget;
                    _isWalking = false;
                    _stopSquatUntil = globalTime + 0.14f;
                    _nextWalkAt = globalTime + RandRange(8.0f, 14.0f);
                    _phraseStartTime = globalTime + RandRange(1.8f, 3.6f);
                    _phraseEndTime = _phraseStartTime + 2.6f;
                    _nextMoveAt = globalTime + RandRange(2.4f, 4.8f);
                    _nextJumpAt = globalTime + RandRange(4.0f, 8.5f);
                }
                else
                {
                    _walkDir = diff > 0f ? 1 : -1;
                    _mobileWalkPos += _walkDir * stepNorm;
                    // Push idle/jump timers ahead so Santa finishes crossing cleanly
                    _phraseStartTime = globalTime + 2.0f;
                    _phraseEndTime = _phraseStartTime + 2.6f;
                    _nextMoveAt = globalTime + 2.6f;
                    _nextJumpAt = globalTime + 4.0f;
                }
            }

            cx = Math.Clamp((int)Math.Round(leftEdge + span * ((_mobileWalkPos + 1f) * 0.5f)), 6, width - 7);
            // Walk across the flat open foreground snow pocket below the tree gifts and safely above the mobile dock
            groundY = Math.Clamp(height - 6, 12, height - 4);
            maxJumpRows = 2.0f;
            isBehindTree = false;
            isDeepBehindTree = false;
            mascotDepth = MascotFrontDepth;
        }
        else
        {
            // Desktop: 3D elliptical stroll around the tree (front lower foreground OR behind the tree!)
            float maxOrbitRx = Math.Min(centerX - 8f, width - 9f - centerX);
            float orbitRx = Math.Clamp(maxTreeRadiusX * 1.15f, 10f, maxOrbitRx);

            float activeJumpDur = SquatDuration + JumpDuration + LandDuration;
            bool busyJumping = !_isTellingLegend && (globalTime - _jumpStartTime) >= 0f && (globalTime - _jumpStartTime) < activeJumpDur;
            bool busyPhrase = !_isTellingLegend && !busyJumping && globalTime >= _phraseStartTime && globalTime < _phraseEndTime;
            bool busyMove = !_isTellingLegend && !busyJumping && globalTime >= _moveStartTime && globalTime < _moveEndTime;

            if (!_isWalking && !_isTellingLegend && !isHovered && !busyJumping && !busyPhrase && !busyMove && globalTime >= _nextWalkAt)
            {
                int nextIdx = _stopIndex == 0 ? 1 : 0;
                float targetAngle = VisibleStops[nextIdx];

                // Always take the back arc behind the tree so Santa never overlaps or covers the tree/gifts
                _walkAngDir = targetAngle > _orbitAngle ? -1 : 1;

                _walkStartAngle = _orbitAngle;
                _walkEndAngle = targetAngle;
                _stopIndex = nextIdx;
                _isWalking = true;
            }

            if (_isWalking && !_isTellingLegend && (!isHovered || MathF.Sin(_orbitAngle) < -0.04f))
            {
                // Keep walking uninterrupted all the way to the opposite side (never stop behind the tree!)
                float angularStep = (WalkSpeedColsPerSec * dt) / Math.Max(8f, orbitRx * 0.85f);
                float remaining = (_walkEndAngle - _orbitAngle) * _walkAngDir;
                if (remaining < 0f) remaining += MathF.Tau;

                if (remaining <= angularStep)
                {
                    _orbitAngle = _walkEndAngle;
                    _isWalking = false;
                    _stopSquatUntil = globalTime + 0.14f;
                    _nextWalkAt = globalTime + RandRange(9.0f, 16.0f);
                    _phraseStartTime = globalTime + RandRange(1.8f, 3.6f);
                    _phraseEndTime = _phraseStartTime + 2.6f;
                    _nextMoveAt = globalTime + RandRange(2.4f, 4.8f);
                    _nextJumpAt = globalTime + RandRange(4.0f, 8.5f);
                }
                else
                {
                    _orbitAngle += _walkAngDir * angularStep;
                    if (_orbitAngle < 0f) _orbitAngle += MathF.Tau;
                    else if (_orbitAngle >= MathF.Tau) _orbitAngle -= MathF.Tau;
                    // Push idle/jump timers safely ahead so nothing freezes Santa mid-walk
                    _phraseStartTime = globalTime + 2.0f;
                    _phraseEndTime = _phraseStartTime + 2.6f;
                    _nextMoveAt = globalTime + 2.6f;
                    _nextJumpAt = globalTime + 4.0f;
                }

                // Tangent dx/dtheta = -sin(theta) * orbitRx -> exact facing direction on screen
                float tangentX = -MathF.Sin(_orbitAngle) * _walkAngDir;
                _walkDir = tangentX >= 0f ? 1 : -1;
            }

            float cosA = MathF.Cos(_orbitAngle);
            float sinA = MathF.Sin(_orbitAngle);
            cx = Math.Clamp((int)Math.Round(centerX + cosA * orbitRx), 8, width - 9);

            int baseSurfaceY = (int)Math.Round(getSurfaceY(cx));
            // Back half (sinA < 0) curves behind the tree; front half (sinA > 0) stays low in the foreground snow.
            int depthOffsetY = (int)MathF.Round(sinA * (sinA >= 0f ? 5.0f : 3.2f));
            groundY = Math.Clamp(baseSurfaceY + depthOffsetY, 12, height - 3);
            maxJumpRows = 4.2f;

            // True 3D occlusion: behind the tree (-2.2f) throughout the entire back arc
            isBehindTree = sinA < -0.001f;
            isDeepBehindTree = isBehindTree && MathF.Abs(cosA) < 0.72f;
            mascotDepth = isBehindTree ? MascotBackDepth : MascotFrontDepth;
        }

        // Prevent random idle states while walking or hidden behind the tree
        bool isActivelyWalking = _isWalking && (!isHovered || isBehindTree) && !_isTellingLegend;

        // Start a random jump when the timer elapses, but NEVER interrupt an active phrase, dance, walk, or legend
        float activeDuration = SquatDuration + JumpDuration + LandDuration;
        bool inJumpSeq = !_isTellingLegend && !isActivelyWalking && (globalTime - _jumpStartTime) >= 0f && (globalTime - _jumpStartTime) < activeDuration;
        bool isSayingPhrase = !_isTellingLegend && !inJumpSeq && !isActivelyWalking && globalTime >= _phraseStartTime && globalTime < _phraseEndTime;

        if (!_isTellingLegend && !inJumpSeq && globalTime >= _nextJumpAt)
        {
            if (isActivelyWalking)
            {
                _nextJumpAt = globalTime + RandRange(2.5f, 4.5f);
            }
            else if (isSayingPhrase)
            {
                // Finish the current phrase first, then jump shortly after
                _nextJumpAt = _phraseEndTime + RandRange(0.45f, 1.3f);
            }
            else if (_idleMove == IdleMove.StepDance && globalTime < _moveEndTime)
            {
                // Let Santa finish his dance before jumping
                _nextJumpAt = _moveEndTime + RandRange(0.6f, 1.4f);
            }
            else
            {
                _jumpStartTime = globalTime;
                _nextJumpAt = globalTime + activeDuration + RandRange(5.0f, 12.0f);
                inJumpSeq = true;
                // Push the next idle phrase slightly after landing so it doesn't overlap the jump
                if (_phraseStartTime < _jumpStartTime + activeDuration + 1.2f)
                {
                    _phraseStartTime = _jumpStartTime + activeDuration + RandRange(1.5f, 3.0f);
                    _phraseEndTime = _phraseStartTime + 2.6f;
                }
            }
        }

        // Advance idle Russian phrase schedule while standing (wave only occasionally, never twice in a row)
        if (!_isTellingLegend && !inJumpSeq && !isActivelyWalking && globalTime >= _phraseEndTime)
        {
            _phraseIndex = (_phraseIndex + 1) % IdleGreetings.Length;
            _phraseStartTime = globalTime + RandRange(2.2f, 4.8f);
            _phraseEndTime = _phraseStartTime + 2.6f;
            _phraseWaves = !_phraseWaves && Rand.NextSingle() < 0.35f;
        }

        // Schedule varied playful idle movements between jumps, walks, and phrases
        bool inIdleMove = !_isTellingLegend && !inJumpSeq && !isActivelyWalking && !isHovered && globalTime >= _moveStartTime && globalTime < _moveEndTime;
        if (!_isTellingLegend && !inJumpSeq && !isActivelyWalking && !isHovered && globalTime >= _nextMoveAt)
        {
            int pick = Rand.Next(4);
            _idleMove = pick switch
            {
                0 => IdleMove.LookAround,
                1 => IdleMove.StepDance,
                2 => IdleMove.Cheer,
                _ => IdleMove.WaveLeft
            };
            float moveDur = _idleMove switch
            {
                IdleMove.LookAround => 2.4f,
                IdleMove.StepDance => 5.5f,
                IdleMove.Cheer => 1.5f,
                _ => 1.6f
            };
            _moveStartTime = globalTime;
            _moveEndTime = globalTime + moveDur;
            _nextMoveAt = _moveEndTime + RandRange(2.6f, 5.6f);
            inIdleMove = true;
        }
        else if (!inIdleMove)
        {
            _idleMove = IdleMove.None;
        }

        int jumpRows = 0;
        int swayDx = 0;
        int eyeOffset = 0;
        bool isJumping = false;
        bool isSquat = false;
        bool isLanding = false;
        bool isWaving = false;
        bool isWavingLeft = false;
        bool isCheering = false;
        bool isDancing = false;
        bool isHappyEyes = false;
        bool isBlink = false;
        string? greeting = null;
        float snowPuffT = -1f;
        float sparklePhase = 0f;

        if (inJumpSeq)
        {
            float elapsed = globalTime - _jumpStartTime;
            if (elapsed < SquatDuration)
            {
                isSquat = true;
            }
            else if (elapsed < SquatDuration + JumpDuration)
            {
                float t = (elapsed - SquatDuration) / JumpDuration;
                float arc = 4f * t * (1f - t);
                jumpRows = (int)MathF.Round(arc * maxJumpRows);
                isJumping = jumpRows > 0;
                sparklePhase = t;
                if (t > 0.12f && t < 0.88f)
                {
                    greeting = "Ho-Ho!";
                }
            }
            else
            {
                float landElapsed = elapsed - SquatDuration - JumpDuration;
                isLanding = true;
                isSquat = landElapsed < LandDuration * 0.45f;
                snowPuffT = landElapsed / LandDuration;
            }
        }
        else if (_isTellingLegend)
        {
            // Calm, friendly storytelling posture (occasional gentle wave while the legend prints out)
            float storyElapsed = globalTime - _legendStartTime;
            isWaving = storyElapsed < 2.2f;
            float blinkSlot = globalTime % 4.8f;
            isBlink = blinkSlot >= 0.10f && blinkSlot < 0.25f;
        }
        else if (isActivelyWalking)
        {
            // Cheerful stroll across the snowdrift: face travel direction, alternating steps
            eyeOffset = _walkDir;
            float blinkSlot = globalTime % 4.6f;
            isBlink = blinkSlot >= 0.10f && blinkSlot < 0.24f;
        }
        else
        {
            // Standing on the snowdrift: hover waves slowly and invites a click
            if (isHovered)
            {
                greeting = "Нажми на меня!";
                isWaving = true;
            }
            else
            {
                if (globalTime >= _phraseStartTime && globalTime < _phraseEndTime)
                {
                    greeting = IdleGreetings[_phraseIndex];
                    isWaving = _phraseWaves;
                }

                // Layer playful idle movements when not already waving right hand
                if (inIdleMove && !isWaving)
                {
                    float mt = globalTime - _moveStartTime;
                    switch (_idleMove)
                    {
                        case IdleMove.LookAround:
                            eyeOffset = mt < 0.9f ? -1 : (mt < 1.5f ? 0 : 1);
                            break;
                        case IdleMove.StepDance:
                            isDancing = true;
                            isHappyEyes = true;
                            int beat = (int)(mt * 3.8f) % 4;
                            swayDx = beat == 1 ? -1 : (beat == 3 ? 1 : 0);
                            break;
                        case IdleMove.Cheer:
                            isCheering = true;
                            isHappyEyes = true;
                            isSquat = mt < 0.22f;
                            break;
                        case IdleMove.WaveLeft:
                            isWavingLeft = true;
                            break;
                    }
                }
            }
            // Occasional calm blink while standing
            float blinkSlot = globalTime % 4.3f;
            isBlink = blinkSlot >= 0.10f && blinkSlot < 0.25f;
        }

        // Hide floating greetings on mobile/compact screens so they don't merge with the tree or gifts;
        // keep only the framed legend bubble triggered on tap.
        if (compact)
        {
            greeting = null;
        }

        int walkBob = 0;
        int walkFrame = 0;
        if (isActivelyWalking)
        {
            // Lively 4-beat cartoon walk cycle: contact -> joyful hop -> contact -> joyful hop
            walkFrame = (int)(globalTime * 6.8f) % 4;
            walkBob = (walkFrame == 1 || walkFrame == 3) ? 1 : 0;
        }
        else if (globalTime < _stopSquatUntil && !inJumpSeq)
        {
            isSquat = true;
        }

        int drawCx = Math.Clamp(cx + swayDx, 6, width - 7);
        int feetY = groundY - jumpRows - walkBob;
        int topY = feetY - 7;

        // Disable click hitbox while deeply hidden behind the tree trunk
        if (isDeepBehindTree && !_isTellingLegend)
        {
            _hitMinX = _hitMinY = 0;
            _hitMaxX = _hitMaxY = -1;
            isHovered = false;
        }
        else
        {
            _hitMinX = Math.Max(0, cx - 5);
            _hitMaxX = Math.Min(width - 1, cx + 5);
            _hitMinY = Math.Max(0, topY);
            _hitMaxY = Math.Min(height - 1, feetY);
            isHovered = HitTest(hoverCol, hoverRow);
        }

        // Festive palette matching the dark night sky scene
        int redMain = ColorRgb.Pack(238, 42, 52);
        int redBright = ColorRgb.Pack(255, 88, 92);
        int redDark = ColorRgb.Pack(176, 26, 36);
        int white = ColorRgb.Pack(246, 248, 255);
        int whiteShade = ColorRgb.Pack(190, 212, 238);
        int skin = ColorRgb.Pack(255, 208, 174);
        int nose = ColorRgb.Pack(255, 108, 118);
        int eye = ColorRgb.Pack(255, 252, 240);
        int gold = ColorRgb.Pack(255, 220, 62);
        int belt = ColorRgb.Pack(78, 82, 98);
        int boot = ColorRgb.Pack(128, 124, 148);
        int snowPuff = ColorRgb.Pack(176, 218, 255);
        int sparkle = ColorRgb.Pack(255, 236, 138);
        int shadowColor = ColorRgb.Pack(36, 48, 72);
        int buckleGlowBg = ColorRgb.Pack(42, 30, 8);

        // Local cell writer that cleanly clips Santa behind the tree's outer cone silhouette on the back arc
        void DrawCell(int x, int y, char c, int color, float depth, int bg = 0)
        {
            if (isBehindTree && IsBehindTreeSilhouette(x, y, centerX, treeBaseY, maxTreeHeight, maxTreeRadiusX))
                return;
            buffer.TrySetCell(x, y, c, color, depth, bg);
        }

        // 1. Soft ground shadow on the snowdrift (shrinks while Santa is airborne or mid-walk bounce)
        int totalLift = jumpRows + walkBob;
        int shadowHalfW = totalLift >= 3 ? 1 : (totalLift >= 1 ? 2 : 3);
        int shadowY = Math.Min(height - 2, groundY + 1);
        for (int dx = -shadowHalfW; dx <= shadowHalfW; dx++)
        {
            char sh = Math.Abs(dx) == shadowHalfW ? '.' : '_';
            DrawCell(cx + dx, shadowY, sh, shadowColor, mascotDepth - 0.5f);
        }

        // 2. Landing snow puffs or cartoonish kicked-up snow dust while walking
        if (isLanding && snowPuffT >= 0f && snowPuffT <= 1f)
        {
            int spread = 4 + (int)MathF.Round(snowPuffT * 2.0f);
            char puffChar = snowPuffT < 0.5f ? '~' : '.';
            DrawCell(cx - spread, groundY, puffChar, snowPuff, mascotDepth + 0.1f);
            DrawCell(cx + spread, groundY, puffChar, snowPuff, mascotDepth + 0.1f);
            if (snowPuffT < 0.7f)
            {
                DrawCell(cx - spread + 1, groundY - 1, '.', whiteShade, mascotDepth + 0.1f);
                DrawCell(cx + spread - 1, groundY - 1, '.', whiteShade, mascotDepth + 0.1f);
            }
        }
        else if (isActivelyWalking)
        {
            int trailSign = -_walkDir;
            bool puffHigh = walkFrame == 1 || walkFrame == 3;
            DrawCell(drawCx + trailSign * 4, groundY, puffHigh ? '~' : '.', snowPuff, mascotDepth - 0.1f);
            DrawCell(drawCx + trailSign * 6, groundY, '.', whiteShade, mascotDepth - 0.2f);
            if (puffHigh)
            {
                DrawCell(drawCx + trailSign * 5, groundY - 1, '·', whiteShade, mascotDepth - 0.1f);
            }
        }

        // Hat compresses cleanly by 1 row on squat; whips slightly behind on cartoonish walk hops
        int pomY = isSquat ? topY + 1 : topY;
        int pomDx = isSquat
            ? 3
            : (isJumping
                ? 0
                : (isActivelyWalking
                    ? (walkBob > 0 ? -_walkDir * 2 : -_walkDir)
                    : (eyeOffset != 0 ? eyeOffset : (isDancing ? -swayDx : (((int)(globalTime * 0.8f) % 2 == 0) ? 1 : 0)))));
        int hatY = topY + 1;
        int brimY = topY + 2;
        int faceY = feetY - 4;

        // 3. Pom-pom (flops right when squatting, sparkles when bouncing/jumping)
        char pomGlyph = (isJumping || isCheering || (isActivelyWalking && walkBob > 0)) ? '*' : ((int)(globalTime * 4f) % 2 == 0 ? 'o' : '°');
        DrawCell(drawCx + pomDx, pomY, pomGlyph, white, mascotDepth);

        // 4. Crimson pointed hat (dx = -2..+2)
        string hatRow = isSquat ? ".###." : "/###\\";
        for (int i = 0; i < hatRow.Length; i++)
        {
            int col = i == 0 || i == 4 ? redDark : (i == 1 ? redBright : redMain);
            DrawCell(drawCx - 2 + i, hatY, hatRow[i], col, mascotDepth);
        }

        // 5. Fluffy white hat brim (dx = -3..+3)
        const string brimRow = "[=====]";
        for (int i = 0; i < brimRow.Length; i++)
        {
            int col = (i % 2 == 0) ? white : whiteShade;
            DrawCell(drawCx - 3 + i, brimY, brimRow[i], col, mascotDepth);
        }

        // 6. Face (dx = -3..+3, joyful ^ eyes on walk hop peak!)
        char eyeChar = (isJumping || isHappyEyes || (isActivelyWalking && walkBob > 0)) ? '^' : (isBlink || isSquat ? '-' : 'o');
        char noseChar = (isJumping || isCheering) ? 'o' : 'v';
        DrawCell(drawCx - 3, faceY, '(', skin, mascotDepth);
        DrawCell(drawCx - 2, faceY, eyeOffset == 1 ? ' ' : eyeChar, eye, mascotDepth);
        DrawCell(drawCx - 1, faceY, eyeOffset == -1 ? noseChar : (eyeOffset == 1 ? eyeChar : ' '), eyeOffset == -1 ? nose : eye, mascotDepth);
        DrawCell(drawCx, faceY, eyeOffset == 0 ? noseChar : (eyeOffset == 1 ? noseChar : ' '), eyeOffset == 0 || eyeOffset == 1 ? nose : 0, mascotDepth);
        DrawCell(drawCx + 1, faceY, eyeOffset == -1 ? eyeChar : ' ', eyeOffset == -1 ? eye : 0, mascotDepth);
        DrawCell(drawCx + 2, faceY, eyeOffset == -1 ? ' ' : eyeChar, eye, mascotDepth);
        DrawCell(drawCx + 3, faceY, ')', skin, mascotDepth);

        // 7. Fluffy white beard + connected arms with mittens (dx = -5..+5)
        int beardY = feetY - 3;
        int coatY = feetY - 2;
        bool waveUp = (isWaving || isWavingLeft) && ((int)(globalTime * 5.0f) % 2 == 0);
        bool cheerHigh = isCheering && ((int)(globalTime * 5.5f) % 2 == 0);
        int armColor = (isJumping || isWaving || isWavingLeft || isCheering || (isActivelyWalking && walkBob > 0)) ? redBright : redMain;

        const string beard = "{wwwww}";
        for (int i = 0; i < beard.Length; i++)
        {
            int col = (i % 2 == 0) ? white : whiteShade;
            DrawCell(drawCx - 3 + i, beardY, beard[i], col, mascotDepth);
        }

        bool walkSwingA = isActivelyWalking && (walkFrame == 0);
        bool walkSwingB = isActivelyWalking && (walkFrame == 2);
        bool walkPump = isActivelyWalking && (walkBob > 0);

        // Left arm: continuous sleeve + white mitten
        if (isJumping || (isCheering && cheerHigh))
        {
            DrawCell(drawCx - 4, beardY, '\\', armColor, mascotDepth);
            DrawCell(drawCx - 5, faceY, 'o', white, mascotDepth);
        }
        else if (isWavingLeft)
        {
            DrawCell(drawCx - 4, beardY, '\\', armColor, mascotDepth);
            if (waveUp)
            {
                DrawCell(drawCx - 4, faceY, '|', armColor, mascotDepth);
                DrawCell(drawCx - 4, brimY, 'o', white, mascotDepth);
            }
            else
            {
                DrawCell(drawCx - 5, faceY, 'o', white, mascotDepth);
            }
        }
        else if (walkPump)
        {
            DrawCell(drawCx - 4, beardY, '\\', armColor, mascotDepth);
            DrawCell(drawCx - 5, faceY, 'o', white, mascotDepth);
        }
        else if (isSquat || isCheering || (isDancing && swayDx < 0) || walkSwingA)
        {
            DrawCell(drawCx - 4, beardY, '-', armColor, mascotDepth);
            DrawCell(drawCx - 5, beardY, 'o', white, mascotDepth);
        }
        else
        {
            DrawCell(drawCx - 4, beardY, '/', armColor, mascotDepth);
            DrawCell(drawCx - 5, coatY, 'o', white, mascotDepth);
        }

        // Right arm: continuous sleeve + white mitten
        if (isJumping || (isCheering && cheerHigh))
        {
            DrawCell(drawCx + 4, beardY, '/', armColor, mascotDepth);
            DrawCell(drawCx + 5, faceY, 'o', white, mascotDepth);
        }
        else if (isWaving)
        {
            DrawCell(drawCx + 4, beardY, '/', armColor, mascotDepth);
            if (waveUp)
            {
                DrawCell(drawCx + 4, faceY, '|', armColor, mascotDepth);
                DrawCell(drawCx + 4, brimY, 'o', white, mascotDepth);
            }
            else
            {
                DrawCell(drawCx + 5, faceY, 'o', white, mascotDepth);
            }
        }
        else if (walkPump)
        {
            DrawCell(drawCx + 4, beardY, '/', armColor, mascotDepth);
            DrawCell(drawCx + 5, faceY, 'o', white, mascotDepth);
        }
        else if (isSquat || isCheering || (isDancing && swayDx > 0) || walkSwingB)
        {
            DrawCell(drawCx + 4, beardY, '-', armColor, mascotDepth);
            DrawCell(drawCx + 5, beardY, 'o', white, mascotDepth);
        }
        else
        {
            DrawCell(drawCx + 4, beardY, '\\', armColor, mascotDepth);
            DrawCell(drawCx + 5, coatY, 'o', white, mascotDepth);
        }

        // 8. Red coat, dark belt & glowing gold buckle (dx = -3..+3)
        DrawCell(drawCx - 3, coatY, '(', redBright, mascotDepth);
        DrawCell(drawCx - 2, coatY, '#', belt, mascotDepth);
        DrawCell(drawCx - 1, coatY, '[', gold, mascotDepth, buckleGlowBg);
        DrawCell(drawCx, coatY, '#', gold, mascotDepth, buckleGlowBg);
        DrawCell(drawCx + 1, coatY, ']', gold, mascotDepth, buckleGlowBg);
        DrawCell(drawCx + 2, coatY, '#', belt, mascotDepth);
        DrawCell(drawCx + 3, coatY, ')', redBright, mascotDepth);

        // 9. White fur coat hem (dx = -3..+3)
        int hemY = feetY - 1;
        const string hemRow = "[=====]";
        for (int i = 0; i < hemRow.Length; i++)
        {
            int col = (i % 2 == 0) ? white : whiteShade;
            DrawCell(drawCx - 3 + i, hemY, hemRow[i], col, mascotDepth);
        }

        // 10. Cute boots (tucked on jumps/walk-hops, lively alternating stride while walking/dancing)
        string bootsRow = (isJumping || (isActivelyWalking && walkBob > 0))
            ? "\"d b\""
            : ((isDancing && swayDx < 0) || walkSwingA
                ? "d   \"b\""
                : ((isDancing && swayDx > 0) || walkSwingB
                    ? "\"d\"   b"
                    : "\"d   b\""));
        int bootStart = drawCx - bootsRow.Length / 2;
        for (int i = 0; i < bootsRow.Length; i++)
        {
            char c = bootsRow[i];
            if (c == ' ') continue;
            int col = c == '"' ? whiteShade : boot;
            DrawCell(bootStart + i, feetY, c, col, mascotDepth);
        }

        // 11. Twinkling sparkles around Santa while jumping
        if (isJumping)
        {
            int blink = (int)(globalTime * 10f);
            char spA = (blink % 2 == 0) ? '+' : '*';
            char spB = (blink % 2 == 0) ? '*' : '+';
            int lift = (int)MathF.Round(sparklePhase * 1.5f);
            DrawCell(cx - 5, topY + 2 - lift, spA, sparkle, mascotDepth + 0.1f);
            DrawCell(cx + 5, topY + 1 - lift, spB, sparkle, mascotDepth + 0.1f);
        }

        // 11.5. Golden starlight halo around Santa on hover or while telling the legend (matches the tree star's glow style)
        if (isHovered || _isTellingLegend)
        {
            float pulse = 0.88f + 0.12f * MathF.Sin(globalTime * 4.2f);
            const int haloRx = 13;
            const int haloRy = 7;
            int haloCy = feetY - 3;

            var chars = buffer.Chars;
            var colors = buffer.Colors;
            var depths = buffer.Depths;

            int msgStart = -1;
            int msgEnd = -1;
            int msgRow = Math.Max(1, topY - 1);
            if (!string.IsNullOrEmpty(greeting))
            {
                msgStart = Math.Clamp(cx - greeting.Length / 2, 1, Math.Max(1, width - greeting.Length - 1)) - 1;
                msgEnd = msgStart + greeting.Length + 1;
            }

            for (int dy = -haloRy; dy <= haloRy; dy++)
            {
                int py = haloCy + dy;
                if (py < 0 || py >= height) continue;

                for (int dx = -haloRx; dx <= haloRx; dx++)
                {
                    int px = cx + dx;
                    if (px < 0 || px >= width) continue;
                    if (isBehindTree && IsBehindTreeSilhouette(px, py, centerX, treeBaseY, maxTreeHeight, maxTreeRadiusX)) continue;

                    int idx = py * width + px;
                    if (depths[idx] >= mascotDepth) continue;

                    float normDist = MathF.Sqrt((dx / (float)haloRx) * (dx / (float)haloRx) + (dy / (float)haloRy) * (dy / (float)haloRy));
                    if (normDist >= 1.0f) continue;

                    float falloff = MathF.Pow(1.0f - normDist, 1.45f) * pulse;
                    if (falloff < 0.06f) continue;

                    int yellowR = Math.Clamp((int)(255 * falloff), 45, 255);
                    int yellowG = Math.Clamp((int)(240 * MathF.Pow(falloff, 1.10f)), 30, 255);
                    int yellowB = Math.Clamp((int)(135 * MathF.Pow(falloff, 2.0f)), 5, 230);

                    if (chars[idx] != '\0' && chars[idx] != ' ' && depths[idx] > -5f)
                    {
                        colors[idx] = ColorRgb.AddGlow(colors[idx], yellowR, yellowG, yellowB, falloff * 0.95f);
                    }
                    else if (!(py == msgRow && px >= msgStart && px <= msgEnd))
                    {
                        char haloChar = falloff switch
                        {
                            > 0.70f => '✦',
                            > 0.52f => '*',
                            > 0.36f => '+',
                            > 0.22f => ':',
                            > 0.12f => '.',
                            _ => '·'
                        };

                        buffer.TrySetCell(px, py, haloChar, ColorRgb.Pack(yellowR, yellowG, yellowB), mascotDepth - 0.1f);
                    }
                }
            }
        }

        // 12. Speech bubble: star legend on click, otherwise short greeting text
        if (_isTellingLegend)
        {
            int maxLineLen = 0;
            for (int i = 0; i < StarLegendLines.Length; i++)
            {
                if (StarLegendLines[i].Text.Length > maxLineLen)
                    maxLineLen = StarLegendLines[i].Text.Length;
            }

            int boxW = Math.Min(width - 2, maxLineLen + 4);
            int innerW = Math.Max(4, boxW - 2);
            int boxH = StarLegendLines.Length + 2;
            int boxLeft = Math.Clamp(cx - boxW / 2, 1, Math.Max(1, width - boxW - 1));
            int boxBottom = Math.Max(boxH, topY - 2);
            int boxTop = Math.Max(1, boxBottom - boxH + 1);
            boxBottom = boxTop + boxH - 1;

            _legendBoxMinX = boxLeft;
            _legendBoxMaxX = boxLeft + boxW - 1;
            _legendBoxMinY = boxTop;
            _legendBoxMaxY = boxBottom;

            int bubbleBg = ColorRgb.Pack(8, 14, 31);
            int borderColor = ColorRgb.Pack(122, 168, 245);
            int cornerColor = ((int)(globalTime * 4f) % 2 == 0) ? gold : sparkle;
            int textWhite = ColorRgb.Pack(234, 242, 255);
            int textGold = ColorRgb.Pack(255, 224, 96);
            float bubbleDepth = BubbleDepth;

            // Background + border
            for (int y = boxTop; y <= boxBottom; y++)
            {
                for (int x = boxLeft; x <= boxLeft + boxW - 1; x++)
                {
                    bool isTop = y == boxTop;
                    bool isBot = y == boxBottom;
                    bool isLeft = x == boxLeft;
                    bool isRight = x == boxLeft + boxW - 1;

                    char ch = ' ';
                    int fg = textWhite;
                    if ((isTop || isBot) && (isLeft || isRight))
                    {
                        ch = '✦';
                        fg = cornerColor;
                    }
                    else if (isTop || isBot)
                    {
                        ch = '─';
                        fg = borderColor;
                    }
                    else if (isLeft || isRight)
                    {
                        ch = '│';
                        fg = borderColor;
                    }

                    buffer.TrySetCell(x, y, ch, fg, bubbleDepth, bubbleBg);
                }
            }

            // Little pointer tail directed at Santa
            int tailX = Math.Clamp(cx, boxLeft + 2, boxLeft + boxW - 3);
            int tailY = boxBottom + 1;
            if (tailY < topY)
            {
                buffer.TrySetCell(tailX, boxBottom, '┬', borderColor, bubbleDepth + 0.05f, bubbleBg);
                buffer.TrySetCell(tailX, tailY, 'v', cornerColor, bubbleDepth + 0.05f);
            }

            // Typewriter reveal for legend lines
            float elapsed = Math.Max(0f, globalTime - _legendStartTime);
            int visibleBudget = (int)(elapsed * LegendCharsPerSecond);
            int drawn = 0;

            for (int i = 0; i < StarLegendLines.Length; i++)
            {
                var (lineText, highlight) = StarLegendLines[i];
                int showLen = Math.Clamp(visibleBudget - drawn, 0, lineText.Length);
                drawn += lineText.Length;

                int rowY = boxTop + 1 + i;
                int startX = boxLeft + 1 + Math.Max(0, (innerW - lineText.Length) / 2);
                int lineColor = highlight ? textGold : textWhite;

                for (int j = 0; j < showLen; j++)
                {
                    int px = startX + j;
                    if (px >= boxLeft + boxW - 1) break;
                    char c = lineText[j];
                    buffer.TrySetCell(px, rowY, c, lineColor, bubbleDepth + 0.05f, bubbleBg);
                }

                if (showLen > 0 && showLen < lineText.Length)
                {
                    int curX = startX + showLen;
                    if (curX < boxLeft + boxW - 1 && ((int)(globalTime * 8f) % 2 == 0))
                    {
                        buffer.TrySetCell(curX, rowY, '_', gold, bubbleDepth + 0.05f, bubbleBg);
                    }
                    break;
                }
            }
        }
        else if (!string.IsNullOrEmpty(greeting))
        {
            _legendBoxMaxX = _legendBoxMinX - 1;
            int msgX = Math.Clamp(cx - greeting.Length / 2, 1, Math.Max(1, width - greeting.Length - 1));
            int msgY = Math.Max(1, topY - 1);
            for (int i = 0; i < greeting.Length; i++)
            {
                char ch = greeting[i];
                if (ch == ' ') continue;
                buffer.TrySetCell(msgX + i, msgY, ch, i % 2 == 0 ? gold : white, mascotDepth + 0.2f);
            }
        }
        else
        {
            _legendBoxMaxX = _legendBoxMinX - 1;
        }
    }
}
