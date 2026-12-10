// Dithered hero background. Safe to load once per page: setup runs on load,
// after fonts settle, on pageshow, and when the hero changes size.
(function () {
  var SCALE = 4;
  var FPS = 16;
  var FRAME_MS = 1000 / FPS;
  var BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
  var MAX_FILL = 0.35;

  function toRgb(hex) {
    var value = (hex || "").replace("#", "");
    if (value.length === 3) value = value[0] + value[0] + value[1] + value[1] + value[2] + value[2];
    var number = parseInt(value, 16);
    if (isNaN(number)) return [240, 238, 223];
    return [(number >> 16) & 255, (number >> 8) & 255, number & 255];
  }

  function setup(canvas) {
    // One animation loop per canvas, ever.
    if (canvas._dither) return canvas._dither;

    var ctx = canvas.getContext("2d");
    if (!ctx) return null;

    var state = { frame: null, width: 0, height: 0, lastDraw: 0 };
    var styles = getComputedStyle(canvas);
    var bg = toRgb(styles.getPropertyValue("--dither-bg").trim() || "#f0eedf");
    var fg = toRgb(styles.getPropertyValue("--dither-fg").trim() || "#d5ddd0");
    var reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

    function resize() {
      var box = canvas.parentElement || canvas;
      var w = Math.max(1, Math.round((canvas.clientWidth || box.clientWidth) / SCALE));
      var h = Math.max(1, Math.round((canvas.clientHeight || box.clientHeight) / SCALE));
      if (w === state.width && h === state.height) return;
      state.width = w;
      state.height = h;
      canvas.width = w;
      canvas.height = h;
    }

    function draw(time) {
      if (state.width === 0 || state.height === 0) return;
      var image = ctx.createImageData(state.width, state.height);
      var data = image.data;
      for (var y = 0; y < state.height; y++) {
        for (var x = 0; x < state.width; x++) {
          var value = 0.5
            + 0.28 * Math.sin(x * 0.14 + time * 0.9)
            + 0.18 * Math.sin(y * 0.11 - time * 0.7)
            + 0.14 * Math.sin((x + y) * 0.06 + time * 1.3);
          value = Math.max(0, Math.min(MAX_FILL, value));
          var threshold = (BAYER[(y % 4) * 4 + (x % 4)] + 0.5) / 16;
          var colour = value > threshold ? fg : bg;
          var i = (y * state.width + x) * 4;
          data[i] = colour[0];
          data[i + 1] = colour[1];
          data[i + 2] = colour[2];
          data[i + 3] = 255;
        }
      }
      ctx.putImageData(image, 0, 0);
    }

    function loop(now) {
      if (!canvas.isConnected) { stop(); return; }
      state.frame = requestAnimationFrame(loop);
      if (now - state.lastDraw < FRAME_MS) return;
      state.lastDraw = now;
      draw(now / 1000);
    }

    function start() {
      if (state.frame !== null) return;
      state.frame = requestAnimationFrame(loop);
    }

    function stop() {
      if (state.frame === null) return;
      cancelAnimationFrame(state.frame);
      state.frame = null;
    }

    function update() {
      if (!canvas.isConnected) { stop(); return; }
      resize();
      if (reducedMotion.matches) { stop(); draw(0); return; }
      start();
    }

    if (typeof ResizeObserver === "function") {
      var observer = new ResizeObserver(function () { update(); });
      observer.observe(canvas.parentElement || canvas);
      state.observer = observer;
    }
    window.addEventListener("resize", update);
    if (reducedMotion.addEventListener) reducedMotion.addEventListener("change", update);
    document.addEventListener("visibilitychange", function () {
      if (document.hidden) stop(); else update();
    });

    canvas._dither = { update: update, stop: stop };
    update();
    return canvas._dither;
  }

  function run() {
    document.querySelectorAll("[data-dither]").forEach(setup);
  }

  // Sizes are only final after layout, and again after webfonts load.
  run();
  if (document.readyState === "loading") document.addEventListener("DOMContentLoaded", run);
  window.addEventListener("load", run);
  if (document.fonts && document.fonts.ready) document.fonts.ready.then(run);
  window.addEventListener("pageshow", function (event) {
    run();
    document.querySelectorAll("[data-dither]").forEach(function (c) {
      if (c._dither) c._dither.update();
    });
    if (event.persisted) run();
  });
})();
