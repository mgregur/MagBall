const canvas = document.getElementById('canvas');
const cover = document.getElementById('cover');
const message = document.getElementById('message');
const progress = document.getElementById('progress');
const play = document.getElementById('play');

function showMessage(text) {
    message.textContent = text;
    message.hidden = false;
    progress.hidden = true;
    play.hidden = true;
    cover.hidden = false;
}

function fail(error) {
    console.error(error);
    showMessage('Something went wrong and MagBall had to stop. Reload the page to try again.');
}

// Browsers only allow full screen as a direct answer to a key or a click, so this can't wait for the game's next frame.
function toggleFullScreen() {
    const change = document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen();
    change.catch(() => {}); // refused, for example inside a frame. The game just stays as it is
}

// The game notices a click on its own button while the mouse is still down. Letting go then counts as the answer.
let fullScreenOnRelease = false;

function listenForFullScreen() {
    window.addEventListener('keydown', event => {
        if (event.code === 'KeyF' && !event.repeat && !event.ctrlKey && !event.metaKey && !event.altKey) toggleFullScreen();
    });
    window.addEventListener('mouseup', () => {
        if (fullScreenOnRelease) toggleFullScreen();
        fullScreenOnRelease = false;
    });
}

function blockBrowserShortcuts() {
    window.addEventListener('contextmenu', event => event.preventDefault());
    window.addEventListener('keydown', event => {
        // Space would scroll or press a button on the page, and F1 opens the browser's help.
        if (!cover.hidden || (event.code !== 'Space' && event.code !== 'F1')) return;
        event.preventDefault();
    });
    // Letting go of a button outside the window is reported to the page instead of the canvas, where raylib would miss
    // it and keep the ball swinging.
    window.addEventListener('mouseup', event => {
        if (event.target !== canvas) canvas.dispatchEvent(new MouseEvent('mouseup', event));
    });
}

async function start() {
    // Imported here, so that devices which can't play don't download it.
    const { dotnet } = await import('./_framework/dotnet.js');
    const { getAssemblyExports, getConfig, runMain, setModuleImports } = await dotnet
        .withModuleConfig({
            canvas,
            onDownloadResourceProgress: (loaded, total) => { progress.value = total ? loaded / total : 0; },
        })
        .create();

    setModuleImports('storage', {
        load: key => localStorage.getItem(key),
        save: (key, value) => localStorage.setItem(key, value),
    });
    setModuleImports('page', {
        toggleFullScreen: () => { fullScreenOnRelease = true; },
    });
    const host = (await getAssemblyExports(getConfig().mainAssemblyName)).MagBall.Web.Host;
    await runMain();

    // Checked every frame, because zooming and moving to another screen don't always send an event. Raylib also
    // changes the size by itself when the pixel ratio changes.
    function fitWindow() {
        const area = canvas.getBoundingClientRect();
        const width = Math.max(1, Math.round(area.width * window.devicePixelRatio));
        const height = Math.max(1, Math.round(area.height * window.devicePixelRatio));
        if (width === canvas.width && height === canvas.height) return;
        host.Resize(width, height, width / Math.max(1, canvas.clientWidth));
    }

    // Also when the size happens to be right already, because the mouse needs its scale.
    host.Resize(1, 1, 1);
    let previous = performance.now();
    let failed = false;
    function draw(seconds, focused) {
        if (failed) return;
        try {
            fitWindow();
            host.Frame(seconds, focused);
        } catch (error) {
            failed = true;
            fail(error);
        }
    }
    function frame(now) {
        draw(Math.max(0, now - previous) / 1000, document.hasFocus());
        previous = now;
        if (!failed) requestAnimationFrame(frame);
    }
    // A hidden tab gets no more frames. This last one pauses the level and the music.
    document.addEventListener('visibilitychange', () => { if (document.hidden) draw(0, false); });

    blockBrowserShortcuts();
    listenForFullScreen();
    message.hidden = true;
    progress.hidden = true;
    play.hidden = false;
    play.focus();
    play.addEventListener('click', () => {
        cover.hidden = true;
        canvas.focus();
        host.EnableSound();
    }, { once: true });
    requestAnimationFrame(frame); // the title screen already moves behind the button
}

if (matchMedia('(any-pointer: fine)').matches) start().catch(fail);
else showMessage('MagBall is played with a mouse. Open this page on a PC.');
