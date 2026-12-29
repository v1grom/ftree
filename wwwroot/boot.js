(() => {
    // Тема из localStorage применяется до первой отрисовки, чтобы загрузочный слой не мигал.
    try {
        const saved = localStorage.getItem('theme');
        if (saved === 'light' || saved === 'dark') document.documentElement.dataset.theme = saved;
    } catch { }

    const boot = document.getElementById('boot');
    if (!boot) return;

    const ENTER_MS = 1200;
    const READY_MS = 720;
    const FADE_MS = 280;
    const FALLBACK_MS = 30000;
    const reduce = matchMedia('(prefers-reduced-motion: reduce)');

    let phase = 'enter';
    let queued = false;
    let timer = 0;
    let finishTimer = 0;
    let fallback = 0;
    let observer = null;

    const setPhase = (name) => {
        phase = name;
        boot.dataset.state = name;
    };

    const clearTimer = () => {
        if (timer) {
            clearTimeout(timer);
            timer = 0;
        }
    };

    const cleanup = () => {
        clearTimer();
        if (finishTimer) {
            clearTimeout(finishTimer);
            finishTimer = 0;
        }
        if (fallback) {
            clearTimeout(fallback);
            fallback = 0;
        }
        if (observer) {
            observer.disconnect();
            observer = null;
        }
        boot.remove();
    };

    const finish = () => {
        if (phase === 'done' || phase === 'fading') return;
        clearTimer();
        phase = 'fading';
        boot.classList.add('is-done');
        boot.setAttribute('aria-hidden', 'true');
        if (reduce.matches) {
            cleanup();
            return;
        }
        finishTimer = setTimeout(cleanup, FADE_MS);
    };

    const startReady = () => {
        if (phase === 'done' || phase === 'fading' || phase === 'ready') return;
        queued = false;
        if (reduce.matches) {
            finish();
            return;
        }
        clearTimer();
        setPhase('ready');
        timer = setTimeout(finish, READY_MS);
    };

    const ready = () => {
        if (phase === 'done' || phase === 'fading' || phase === 'ready') return;
        if (reduce.matches) {
            finish();
            return;
        }
        if (phase === 'enter') {
            queued = true;
            return;
        }
        startReady();
    };

    timer = setTimeout(() => {
        timer = 0;
        if (phase !== 'enter') return;
        if (reduce.matches) {
            setPhase('wait');
            return;
        }
        if (queued) startReady();
        else setPhase('wait');
    }, ENTER_MS);

    const errorUi = document.getElementById('blazor-error-ui');
    if (errorUi && 'MutationObserver' in window) {
        observer = new MutationObserver(() => {
            if (getComputedStyle(errorUi).display !== 'none') {
                clearTimer();
                finish();
            }
        });
        observer.observe(errorUi, { attributes: true, attributeFilter: ['style', 'class', 'hidden'] });
    }

    fallback = setTimeout(() => {
        if (phase !== 'done' && phase !== 'fading') finish();
    }, FALLBACK_MS);

    window.kindredBoot = { ready };
})();
