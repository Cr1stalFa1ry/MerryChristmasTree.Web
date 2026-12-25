// Fullscreen Interactive Terminal Canvas & Audio Engine for Merry Christmas Tree
(function () {
    const charCache = new Array(65536);

    let canvas = null;
    let ctx = null;
    let dotNetRef = null;
    let audio = null;

    let isAudioPlaying = false;
    let isMuted = false;
    let isCrtEnabled = false;

    let cols = 100;
    let rows = 45;
    let cellW = 10;
    let cellH = 18;
    let dpr = 1;

    let lastTime = 0;
    let isRunning = false;
    let isPausedByVisibility = false;
    let lastIsMobile = null;

    function checkAndSyncMobileMode() {
        const isMobile = window.innerWidth <= 768;
        if (dotNetRef && isMobile !== lastIsMobile) {
            lastIsMobile = isMobile;
            try {
                dotNetRef.invokeMethodAsync('SetMobileMode', isMobile);
            } catch { }
        }
    }

    let crtBulgeTimer = null;
    let lastBulgeW = 0;
    let lastBulgeH = 0;
    let crtRemapperInstalled = false;
    const crtRemappedEvents = new WeakSet();

    const CRT_CORNER = 0.30;
    const CRT_BULGE = 0.45;
    const CRT_MAX_DISP = 0.32;
    const CRT_CURVE_RATIO = 0.065;

    function clampByte(val) {
        return Math.max(0, Math.min(255, Math.round(val)));
    }

    function computeCrtDisplacement(u, v) {
        const u2 = u * u;
        const v2 = v * v;
        const bulge = (1 - u2) * (1 - v2);
        return {
            dx: u * (CRT_CORNER * v2 - CRT_BULGE * bulge),
            dy: v * (CRT_CORNER * u2 - CRT_BULGE * bulge)
        };
    }

    function getCrtBulgeScale(w, h) {
        return Math.round(Math.min(w, h) * CRT_CURVE_RATIO * CRT_MAX_DISP * 2);
    }

    // Safari (WebKit) ignores/misaligns SVG feDisplacementMap filters over HTML layers,
    // so keep CRT color/scanline/grille modes enabled there without geometric curvature or coordinate remapping.
    const isCrtCurveSupported = (() => {
        const ua = navigator.userAgent || '';
        const isSafari = /Safari/i.test(ua) && !/Chrome|Chromium|CriOS|Edg|OPR|Opera|Firefox|FxiOS|YaBrowser|Brave/i.test(ua);
        return !isSafari;
    })();

    function isCrtCurveActive() {
        return isCrtCurveSupported && window.innerWidth > 768 && !!document.querySelector('.crt-viewport.crt-curved');
    }

    function getCrtSourcePoint(vx, vy) {
        const w = Math.max(1, window.innerWidth);
        const h = Math.max(1, window.innerHeight);
        const u = w > 1 ? (vx / (w - 1)) * 2 - 1 : 0;
        const v = h > 1 ? (vy / (h - 1)) * 2 - 1 : 0;
        const { dx, dy } = computeCrtDisplacement(u, v);
        const r = clampByte(128 + (dx / CRT_MAX_DISP) * 127);
        const g = clampByte(128 + (dy / CRT_MAX_DISP) * 127);
        const scale = getCrtBulgeScale(w, h);
        return {
            x: vx + scale * (r / 255 - 0.5),
            y: vy + scale * (g / 255 - 0.5),
            w,
            h
        };
    }

    function dispatchRemappedPointer(type, sourceEvent, target, sx, sy) {
        const init = {
            bubbles: true,
            cancelable: true,
            view: window,
            clientX: sx,
            clientY: sy,
            screenX: sourceEvent.screenX,
            screenY: sourceEvent.screenY,
            button: sourceEvent.button,
            buttons: sourceEvent.buttons,
            detail: sourceEvent.detail,
            ctrlKey: sourceEvent.ctrlKey,
            shiftKey: sourceEvent.shiftKey,
            altKey: sourceEvent.altKey,
            metaKey: sourceEvent.metaKey
        };
        let evt;
        if (type.startsWith('pointer') && typeof PointerEvent === 'function') {
            evt = new PointerEvent(type, {
                ...init,
                pointerId: sourceEvent.pointerId,
                pointerType: sourceEvent.pointerType || 'mouse',
                isPrimary: sourceEvent.isPrimary
            });
        } else {
            evt = new MouseEvent(type, init);
        }
        crtRemappedEvents.add(evt);
        target.dispatchEvent(evt);
    }

    function installCrtPointerRemapper() {
        if (crtRemapperInstalled) return;
        crtRemapperInstalled = true;

        const interactiveSelector = 'button, a, [role="button"], input, select, textarea, label';
        const handleEvent = (e) => {
            if (!e.isTrusted || crtRemappedEvents.has(e) || !isCrtCurveActive()) return;

            const src = getCrtSourcePoint(e.clientX, e.clientY);
            if (src.x < 0 || src.y < 0 || src.x >= src.w || src.y >= src.h) {
                if (e.type === 'click' || e.type === 'dblclick' || e.type === 'mousedown' || e.type === 'pointerdown') {
                    e.preventDefault();
                    e.stopImmediatePropagation();
                }
                return;
            }

            const realTarget = document.elementFromPoint(src.x, src.y);
            if (!realTarget) return;

            if (e.type === 'click') {
                const clickTarget = realTarget.closest(interactiveSelector) || realTarget;
                const origInteractive = e.target && e.target.closest ? e.target.closest(interactiveSelector) : null;
                if (clickTarget !== canvas && (realTarget === e.target || (origInteractive && origInteractive === clickTarget))) {
                    return;
                }

                e.preventDefault();
                e.stopImmediatePropagation();

                if (clickTarget !== canvas && typeof clickTarget.click === 'function') {
                    const tag = clickTarget.tagName;
                    if (tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT') {
                        clickTarget.focus();
                        if (tag === 'SELECT' && typeof clickTarget.showPicker === 'function') {
                            try { clickTarget.showPicker(); } catch { }
                        }
                    }
                    clickTarget.click();
                } else {
                    dispatchRemappedPointer('click', e, realTarget, src.x, src.y);
                }
                return;
            }

            if (realTarget === e.target) return;

            e.preventDefault();
            e.stopImmediatePropagation();
            dispatchRemappedPointer(e.type, e, realTarget, src.x, src.y);
        };

        // Only remap click/dblclick edge misses — never intercept pointerdown/pointerup/mousedown/mouseup
        // so native setPointerCapture, window dragging/resizing, focus, and :active states stay intact.
        for (const eventType of ['click', 'dblclick']) {
            document.addEventListener(eventType, handleEvent, true);
        }

        // Sync visual hover highlight & cursor in curved CRT mode so buttons light up directly under the cursor
        let lastHoverEl = null;
        let lastHoverDots = null;
        let lastHoverWasCanvas = false;

        const clearCrtHover = () => {
            if (lastHoverEl) {
                lastHoverEl.classList.remove('crt-hover');
                lastHoverEl = null;
            }
            if (lastHoverDots) {
                lastHoverDots.classList.remove('crt-hover');
                lastHoverDots = null;
            }
            const vp = document.querySelector('.crt-viewport');
            if (vp && vp.style.cursor) {
                vp.style.cursor = '';
            }
            if (lastHoverWasCanvas) {
                lastHoverWasCanvas = false;
                if (canvas) canvas.style.cursor = 'default';
                if (dotNetRef) {
                    try { dotNetRef.invokeMethod('OnCanvasHover', -1, -1); } catch { }
                }
            }
        };

        document.addEventListener('mousemove', (e) => {
            if (!isCrtCurveActive()) {
                clearCrtHover();
                return;
            }

            const src = getCrtSourcePoint(e.clientX, e.clientY);
            if (src.x < 0 || src.y < 0 || src.x >= src.w || src.y >= src.h) {
                clearCrtHover();
                return;
            }

            const realTarget = document.elementFromPoint(src.x, src.y);
            let hoverEl = realTarget && realTarget.closest ? realTarget.closest(interactiveSelector) : null;
            if (hoverEl && hoverEl.disabled) hoverEl = null;

            const hoverDots = realTarget && realTarget.closest ? realTarget.closest('.console-dots') : null;

            if (hoverEl !== lastHoverEl) {
                if (lastHoverEl) lastHoverEl.classList.remove('crt-hover');
                if (hoverEl) hoverEl.classList.add('crt-hover');
                lastHoverEl = hoverEl;
            }
            if (hoverDots !== lastHoverDots) {
                if (lastHoverDots) lastHoverDots.classList.remove('crt-hover');
                if (hoverDots) hoverDots.classList.add('crt-hover');
                lastHoverDots = hoverDots;
            }

            const vp = document.querySelector('.crt-viewport.crt-curved');
            if (realTarget === canvas && canvas && dotNetRef) {
                lastHoverWasCanvas = true;
                const rect = canvas.getBoundingClientRect();
                const col = Math.floor((src.x - rect.left) / cellW);
                const row = Math.floor((src.y - rect.top) / cellH);
                let isCanvasHovering = false;
                try {
                    isCanvasHovering = dotNetRef.invokeMethod('OnCanvasHover', col, row);
                } catch { }
                canvas.style.cursor = isCanvasHovering ? 'pointer' : 'default';
                if (vp) vp.style.cursor = isCanvasHovering ? 'pointer' : '';
            } else {
                if (lastHoverWasCanvas) {
                    lastHoverWasCanvas = false;
                    if (canvas) canvas.style.cursor = 'default';
                    if (dotNetRef) {
                        try { dotNetRef.invokeMethod('OnCanvasHover', -1, -1); } catch { }
                    }
                }
                if (vp) {
                    if (hoverEl) {
                        const tag = hoverEl.tagName;
                        vp.style.cursor = (tag === 'INPUT' || tag === 'TEXTAREA') ? 'text' : 'pointer';
                    } else {
                        vp.style.cursor = '';
                    }
                }
            }
        }, { passive: true });

        document.addEventListener('mouseleave', clearCrtHover);
    }

    function buildCrtBulge(force) {
        if (!isCrtCurveSupported || window.innerWidth <= 768) return;
        const w = Math.max(1, Math.round(window.innerWidth));
        const h = Math.max(1, Math.round(window.innerHeight));
        const existingFilter = document.getElementById('crt-bulge');
        if (!force && existingFilter && w === lastBulgeW && h === lastBulgeH) return;

        lastBulgeW = w;
        lastBulgeH = h;

        const svgNS = 'http://www.w3.org/2000/svg';
        const xlinkNS = 'http://www.w3.org/1999/xlink';

        let host = document.getElementById('crt-svg-host');
        if (!host) {
            host = document.createElementNS(svgNS, 'svg');
            host.setAttribute('id', 'crt-svg-host');
            host.setAttribute('width', '1');
            host.setAttribute('height', '1');
            host.setAttribute('aria-hidden', 'true');
            host.style.cssText = 'position:fixed;left:-10px;top:-10px;width:1px;height:1px;opacity:0;pointer-events:none;';
            const defs = document.createElementNS(svgNS, 'defs');
            defs.setAttribute('id', 'crt-svg-defs');
            host.appendChild(defs);
            document.body.prepend(host);
        }

        const defs = document.getElementById('crt-svg-defs');
        if (!defs) return;

        const mapSize = 1024;
        const off = document.createElement('canvas');
        off.width = mapSize;
        off.height = mapSize;
        const octx = off.getContext('2d');
        const img = octx.createImageData(mapSize, mapSize);
        const data = img.data;

        // Normalized spherical CRT glass displacement map centered at 128:
        // Uses the full 0..255 R/G dynamic range to reduce quantization grain on text.
        for (let y = 0; y < mapSize; y++) {
            const v = (y / (mapSize - 1)) * 2 - 1;
            for (let x = 0; x < mapSize; x++) {
                const u = (x / (mapSize - 1)) * 2 - 1;
                const { dx, dy } = computeCrtDisplacement(u, v);
                const idx = (y * mapSize + x) * 4;
                data[idx] = clampByte(128 + (dx / CRT_MAX_DISP) * 127);
                data[idx + 1] = clampByte(128 + (dy / CRT_MAX_DISP) * 127);
                data[idx + 2] = 128;
                data[idx + 3] = 255;
            }
        }

        octx.putImageData(img, 0, 0);
        const url = off.toDataURL('image/png');

        const old = document.getElementById('crt-bulge');
        if (old) old.remove();

        const filter = document.createElementNS(svgNS, 'filter');
        filter.setAttribute('id', 'crt-bulge');
        filter.setAttribute('filterUnits', 'userSpaceOnUse');
        filter.setAttribute('primitiveUnits', 'userSpaceOnUse');
        filter.setAttribute('x', '0');
        filter.setAttribute('y', '0');
        filter.setAttribute('width', String(w));
        filter.setAttribute('height', String(h));
        filter.setAttribute('color-interpolation-filters', 'sRGB');

        const feImage = document.createElementNS(svgNS, 'feImage');
        feImage.setAttribute('x', '0');
        feImage.setAttribute('y', '0');
        feImage.setAttribute('width', String(w));
        feImage.setAttribute('height', String(h));
        feImage.setAttribute('preserveAspectRatio', 'none');
        feImage.setAttribute('result', 'map');
        feImage.setAttribute('href', url);
        feImage.setAttributeNS(xlinkNS, 'xlink:href', url);

        const disp = document.createElementNS(svgNS, 'feDisplacementMap');
        disp.setAttribute('in', 'SourceGraphic');
        disp.setAttribute('in2', 'map');
        disp.setAttribute('scale', String(getCrtBulgeScale(w, h)));
        disp.setAttribute('xChannelSelector', 'R');
        disp.setAttribute('yChannelSelector', 'G');

        filter.appendChild(feImage);
        filter.appendChild(disp);
        defs.appendChild(filter);
    }

    function scheduleCrtBulgeRebuild() {
        if (!isCrtCurveSupported || window.innerWidth <= 768) return;
        if (crtBulgeTimer) clearTimeout(crtBulgeTimer);
        crtBulgeTimer = setTimeout(() => buildCrtBulge(false), 120);
    }

    window.treeTerminal = {
        isCrtCurveSupported: function () {
            return isCrtCurveSupported;
        },

        ensureCrtBulge: function () {
            if (!isCrtCurveSupported) return;
            buildCrtBulge(false);
        },

        init: function (canvasElement, audioElement, dotNetReference) {
            canvas = canvasElement;
            ctx = canvas.getContext('2d', { alpha: false });
            audio = audioElement;
            dotNetRef = dotNetReference;

            if (isCrtCurveSupported) {
                buildCrtBulge(true);
                installCrtPointerRemapper();
            }
            lastIsMobile = null;
            this.resize();
            checkAndSyncMobileMode();
            window.addEventListener('resize', () => {
                this.resize();
                scheduleCrtBulgeRebuild();
            });
            window.addEventListener('orientationchange', () => setTimeout(() => this.resize(), 120));

            // Ensure container receives keyboard events immediately
            const container = document.getElementById('main-container');
            if (container) container.focus();

            // Mouse hover hit-testing inside the terminal (skipped in curved CRT mode where document mousemove handles it)
            canvas.addEventListener('mousemove', (e) => {
                if (!dotNetRef || isCrtCurveActive()) return;
                const rect = canvas.getBoundingClientRect();
                const col = Math.floor((e.clientX - rect.left) / cellW);
                const row = Math.floor((e.clientY - rect.top) / cellH);
                try {
                    const isHovering = dotNetRef.invokeMethod('OnCanvasHover', col, row);
                    canvas.style.cursor = isHovering ? 'pointer' : 'default';
                } catch {
                    // Fallback if sync invoke unavailable
                }
            });

            canvas.addEventListener('mouseleave', () => {
                canvas.style.cursor = 'default';
                if (dotNetRef) {
                    try {
                        dotNetRef.invokeMethod('OnCanvasHover', -1, -1);
                    } catch { }
                }
            });

            // Click hit-testing inside the terminal
            canvas.addEventListener('click', (e) => {
                if (container) container.focus();

                if (!dotNetRef) {
                    if (!isAudioPlaying && !isMuted) {
                        this.playAudio();
                    }
                    return;
                }

                const pt = (isCrtCurveActive() && !crtRemappedEvents.has(e))
                    ? getCrtSourcePoint(e.clientX, e.clientY)
                    : { x: e.clientX, y: e.clientY };
                const rect = canvas.getBoundingClientRect();
                const col = Math.floor((pt.x - rect.left) / cellW);
                const row = Math.floor((pt.y - rect.top) / cellH);

                try {
                    const action = dotNetRef.invokeMethod('OnCanvasClick', col, row);
                    if (action === 'music') {
                        const muted = this.toggleMute();
                        dotNetRef.invokeMethod('SyncAudioMuted', muted);
                    } else if (action === 'crt') {
                        const crt = this.toggleCrt();
                        dotNetRef.invokeMethod('SyncCrtState', crt);
                    } else if (action === 'fullscreen') {
                        dotNetRef.invokeMethodAsync('ToggleTreeWindowedFromCanvas');
                    } else if (action === 'wish_open') {
                        dotNetRef.invokeMethodAsync('OpenWishesFromCanvas');
                    } else if (action === 'wish_close') {
                        dotNetRef.invokeMethodAsync('DismissWishFromCanvas');
                    } else if (action === 'session_close') {
                        dotNetRef.invokeMethodAsync('CloseSessionFromCanvas');
                    } else if (action === 'tree_minimize') {
                        dotNetRef.invokeMethodAsync('MinimizeFromCanvas');
                    }
                } catch (err) {
                    console.error("Click handling error:", err);
                }
            });

            // Global keyboard listener so shortcuts & Enter work even if #main-container doesn't have focus
            document.addEventListener('keydown', (e) => {
                if (e.ctrlKey || e.metaKey || e.altKey) return;
                const tag = e.target && e.target.tagName;
                if ((tag === 'INPUT' || tag === 'TEXTAREA') && e.code !== 'Escape') {
                    return;
                }
                if (dotNetRef) {
                    dotNetRef.invokeMethodAsync('OnGlobalKeyDown', e.code || '', e.key || '');
                }
            });

            // Handle page visibility change (pause animation when tab hidden to save battery & CPU)
            document.addEventListener('visibilitychange', () => {
                if (document.hidden) {
                    isPausedByVisibility = true;
                } else {
                    isPausedByVisibility = false;
                    lastTime = performance.now();
                }
            });

            // Start animation loop
            isRunning = true;
            lastTime = performance.now();
            requestAnimationFrame((t) => this.loop(t));
        },

        resize: function () {
            if (!canvas) return;

            const parent = canvas.parentElement;
            const rect = parent ? parent.getBoundingClientRect() : null;
            const windowW = (rect && rect.width > 50) ? rect.width : window.innerWidth;
            const windowH = (rect && rect.height > 50) ? rect.height : window.innerHeight;

            dpr = Math.min(window.devicePixelRatio || 1, 2);

            const isNarrowPortrait = windowW < windowH * 1.15;
            if (isNarrowPortrait) {
                // Half-density ASCII grid on phones so glyphs and HUD buttons are larger and readable
                const targetCols = Math.max(48, Math.min(64, Math.round(windowW / 6.8)));
                cellW = windowW / targetCols;
                const idealCellH = cellW / 0.53;
                rows = Math.max(25, Math.floor(windowH / idealCellH));
                cols = targetCols;
                cellH = windowH / rows;
            } else {
                const targetCellH = Math.max(14, Math.min(22, Math.floor(windowH / 50)));
                rows = Math.max(25, Math.floor(windowH / targetCellH));

                const targetCellW = targetCellH * 0.53;
                cols = Math.max(50, Math.floor(windowW / targetCellW));

                cellW = windowW / cols;
                cellH = windowH / rows;
            }

            canvas.width = Math.round(windowW * dpr);
            canvas.height = Math.round(windowH * dpr);

            canvas.style.width = `${windowW}px`;
            canvas.style.height = `${windowH}px`;

            checkAndSyncMobileMode();
        },

        loop: function (timestamp) {
            if (!isRunning) return;

            requestAnimationFrame((t) => this.loop(t));

            if (isPausedByVisibility || !dotNetRef) {
                lastTime = timestamp;
                return;
            }

            const dt = lastTime === 0 ? 0.016 : Math.min((timestamp - lastTime) / 1000, 0.1);
            lastTime = timestamp;

            dotNetRef.invokeMethodAsync('OnFrame', dt, cols, rows).then((frameBytes) => {
                if (frameBytes) {
                    this.render(frameBytes);
                }
            }).catch(err => {
                console.error("Frame render error:", err);
            });
        },

        render: function (frameBytes) {
            if (!ctx || !canvas) return;

            const total = cols * rows;
            const scaledCellW = cellW * dpr;
            const scaledCellH = cellH * dpr;

            ctx.fillStyle = '#030509';
            ctx.fillRect(0, 0, canvas.width, canvas.height);

            const fontSize = Math.floor(scaledCellH * 0.88);
            ctx.font = `${fontSize}px "Cascadia Code", "Fira Code", Consolas, "Courier New", monospace`;
            ctx.textBaseline = 'middle';
            ctx.textAlign = 'center';

            let currentFgColor = -1;

            for (let i = 0; i < total; i++) {
                const offset = i * 8;
                if (offset + 7 >= frameBytes.length) break;

                const charCode = frameBytes[offset] | (frameBytes[offset + 1] << 8);

                const bgR = frameBytes[offset + 5];
                const bgG = frameBytes[offset + 6];
                const bgB = frameBytes[offset + 7];

                const col = i % cols;
                const row = Math.floor(i / cols);
                const x = col * scaledCellW;
                const y = row * scaledCellH;

                if (bgR !== 0 || bgG !== 0 || bgB !== 0) {
                    ctx.fillStyle = `rgb(${bgR},${bgG},${bgB})`;
                    ctx.fillRect(x, y, Math.ceil(scaledCellW), Math.ceil(scaledCellH));
                    currentFgColor = -1;
                }

                if (charCode > 32) {
                    const fgR = frameBytes[offset + 2];
                    const fgG = frameBytes[offset + 3];
                    const fgB = frameBytes[offset + 4];
                    const fgColorKey = (fgR << 16) | (fgG << 8) | fgB;

                    if (fgColorKey !== currentFgColor) {
                        ctx.fillStyle = `rgb(${fgR},${fgG},${fgB})`;
                        currentFgColor = fgColorKey;
                    }

                    let glyph = charCache[charCode];
                    if (!glyph) {
                        glyph = String.fromCharCode(charCode);
                        charCache[charCode] = glyph;
                    }

                    ctx.fillText(glyph, x + scaledCellW / 2, y + scaledCellH / 2);
                }
            }
        },

        playAudio: function () {
            if (!audio) return;
            audio.muted = isMuted;
            const playPromise = audio.play();
            if (playPromise !== undefined) {
                playPromise.then(() => {
                    isAudioPlaying = true;
                }).catch(e => {
                    isAudioPlaying = false;
                    console.log("Audio play postponed until gesture:", e);
                });
            }
        },

        tryAutoPlay: async function () {
            if (!audio) return false;
            isMuted = false;
            audio.muted = false;
            try {
                await audio.play();
                isAudioPlaying = true;
                return true;
            } catch {
                isAudioPlaying = false;
                return false;
            }
        },

        pauseAudio: function () {
            if (audio) {
                audio.pause();
                isAudioPlaying = false;
            }
        },

        stopAudio: function () {
            if (audio) {
                audio.pause();
                audio.currentTime = 0;
                isAudioPlaying = false;
            }
        },

        toggleMute: function () {
            if (!audio) return false;
            // If autoplay was blocked and audio hasn't started yet, start it unmuted on the first press
            if (audio.paused) {
                isMuted = false;
                audio.muted = false;
                this.playAudio();
                return false;
            }
            isMuted = !isMuted;
            audio.muted = isMuted;
            return isMuted;
        },

        toggleCrt: function () {
            isCrtEnabled = !isCrtEnabled;
            const container = document.getElementById('main-container');
            if (container) {
                container.classList.toggle('crt-active', isCrtEnabled);
            }
            return isCrtEnabled;
        },

        toggleFullscreen: function () {
            if (!document.fullscreenElement) {
                document.documentElement.requestFullscreen().catch(() => {});
            } else {
                if (document.exitFullscreen) {
                    document.exitFullscreen().catch(() => {});
                }
            }
        },

        focusElement: function (el) {
            if (el) {
                setTimeout(() => el.focus(), 20);
            }
        },

        focusContainer: function () {
            const container = document.getElementById('main-container');
            if (container) container.focus();
        },

        saveWish: function (wishText) {
            try {
                localStorage.setItem('mct_new_year_wish', wishText || '');
            } catch { }
        },

        loadWish: function () {
            try {
                return localStorage.getItem('mct_new_year_wish') || '';
            } catch {
                return '';
            }
        },

        enableWindowDrag: function (windowEl) {
            if (!windowEl) return;

            const titlebar = windowEl.querySelector('.console-titlebar');
            if (!titlebar || titlebar.dataset.dragInit) return;
            titlebar.dataset.dragInit = '1';

            let isDragging = false;
            let grabOffsetX = 0;
            let grabOffsetY = 0;

            titlebar.addEventListener('pointerdown', (e) => {
                if (e.button !== 0) return;
                if (e.target && e.target.closest && e.target.closest('.console-dot')) return;
                if (windowEl.classList.contains('maximized')) return;
                if (windowEl.classList.contains('app-container') && !windowEl.classList.contains('windowed')) return;

                const rect = windowEl.getBoundingClientRect();
                windowEl.style.position = 'fixed';
                windowEl.style.left = `${rect.left}px`;
                windowEl.style.top = `${rect.top}px`;
                windowEl.style.marginLeft = '0px';
                windowEl.style.marginTop = '0px';
                windowEl.style.width = `${rect.width}px`;
                windowEl.style.height = `${rect.height}px`;
                windowEl.style.setProperty('--drag-x', '0px');
                windowEl.style.setProperty('--drag-y', '0px');
                windowEl.style.transform = 'none';

                isDragging = true;
                grabOffsetX = e.clientX - rect.left;
                grabOffsetY = e.clientY - rect.top;
                try { titlebar.setPointerCapture(e.pointerId); } catch { }
            });

            const endDrag = () => { isDragging = false; };

            window.addEventListener('pointermove', (e) => {
                if (!isDragging) return;
                if ((e.buttons & 1) === 0) {
                    endDrag();
                    return;
                }
                const minTop = 28; // keep below OS menubar
                // Clamp the pointer coordinates to the desktop bounds (windows themselves may extend past left/right/bottom edges)
                const clampedX = Math.max(0, Math.min(window.innerWidth, e.clientX));
                const clampedY = Math.max(minTop, Math.min(window.innerHeight, e.clientY));
                const newLeft = clampedX - grabOffsetX;
                const newTop = Math.max(minTop, clampedY - grabOffsetY);
                windowEl.style.left = `${newLeft}px`;
                windowEl.style.top = `${newTop}px`;
            });

            window.addEventListener('pointerup', endDrag);
            window.addEventListener('pointercancel', endDrag);
            window.addEventListener('blur', endDrag);
        },

        clearCanvas: function () {
            if (ctx && canvas) {
                ctx.fillStyle = '#030509';
                ctx.fillRect(0, 0, canvas.width, canvas.height);
            }
        },

        copyWindowRect: function (fromEl, toEl) {
            if (!fromEl || !toEl) return;
            const rect = fromEl.getBoundingClientRect();
            if (rect.width < 100 || rect.height < 100) return;
            toEl.style.position = 'fixed';
            toEl.style.left = `${rect.left}px`;
            toEl.style.top = `${rect.top}px`;
            toEl.style.width = `${rect.width}px`;
            toEl.style.height = `${rect.height}px`;
            toEl.style.marginLeft = '0px';
            toEl.style.marginTop = '0px';
            toEl.style.setProperty('--drag-x', '0px');
            toEl.style.setProperty('--drag-y', '0px');
            toEl.style.transform = 'none';
        },

        enableWindowResize: function (windowEl, shouldResizeCanvas) {
            if (!windowEl) return;
            const handle = windowEl.querySelector('.window-resize-handle');
            if (!handle || handle.dataset.resizeInit) return;
            handle.dataset.resizeInit = '1';

            let isResizing = false;
            let startX = 0;
            let startY = 0;
            let startW = 0;
            let startH = 0;
            let anchorLeft = 0;
            let anchorTop = 0;

            handle.addEventListener('pointerdown', (e) => {
                if (e.button !== 0) return;
                if (windowEl.classList.contains('maximized')) return;
                if (windowEl.classList.contains('app-container') && !windowEl.classList.contains('windowed')) return;
                e.stopPropagation();

                const rect = windowEl.getBoundingClientRect();
                anchorLeft = rect.left;
                anchorTop = rect.top;
                windowEl.style.position = 'fixed';
                windowEl.style.left = `${anchorLeft}px`;
                windowEl.style.top = `${anchorTop}px`;
                windowEl.style.marginLeft = '0px';
                windowEl.style.marginTop = '0px';
                windowEl.style.setProperty('--drag-x', '0px');
                windowEl.style.setProperty('--drag-y', '0px');
                windowEl.style.transform = 'none';

                isResizing = true;
                startX = e.clientX;
                startY = e.clientY;
                startW = rect.width;
                startH = rect.height;
                try { handle.setPointerCapture(e.pointerId); } catch { }
            });

            const endResize = () => { isResizing = false; };

            window.addEventListener('pointermove', (e) => {
                if (!isResizing) return;
                if ((e.buttons & 1) === 0) {
                    endResize();
                    return;
                }
                const minW = 380;
                const minH = 260;
                const maxW = Math.max(minW, window.innerWidth - anchorLeft);
                const maxH = Math.max(minH, window.innerHeight - anchorTop);
                const newW = Math.max(minW, Math.min(maxW, startW + (e.clientX - startX)));
                const newH = Math.max(minH, Math.min(maxH, startH + (e.clientY - startY)));
                windowEl.style.width = `${newW}px`;
                windowEl.style.height = `${newH}px`;
                if (shouldResizeCanvas) {
                    this.resize();
                }
            });

            window.addEventListener('pointerup', endResize);
            window.addEventListener('pointercancel', endResize);
            window.addEventListener('blur', endResize);
        }
    };
})();
