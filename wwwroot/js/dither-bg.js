// Animated ordered-dither background for the About hero.
// Small canvas at 1/4 size, scaled up by CSS. No libraries.
(function () {
  var canvas = document.querySelector("[data-dither]");
  if (!canvas) return;

  var ctx = canvas.getContext("2d");
  if (!ctx) return;

  var SCALE = 4;              // render at 1/4 of the hero size
  var FPS = 16;               // slow, cheap animation
  var FRAME_MS = 1000 / FPS;
  var BAYER = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];

  var styles = getComputedStyle(canvas);
  var bg = toRgb(styles.getPropertyValue("--dither-bg").trim() || "#f0eedf");
  var fg = toRgb(styles.getPropertyValue("--dither-fg").trim() || "#d5ddd0");

  // Never fill more than ~35% of the cells, so the pattern stays light.
  var MAX_FILL = 0.35;

  var width = 0;
  var height = 0;
  var frame = null;
  var lastDraw = 0;
  var reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)");

  function toRgb(hex) {
    var value = hex.replace("#", "");

    if (value.length === 3) {
      value = value[0] + value[0] + value[1] + value[1] + value[2] + value[2];
    }

    var number = parseInt(value, 16);

    return [(number >> 16) & 255, (number >> 8) & 255, number & 255];
  }

  function resize() {
    var w = Math.max(1, Math.round(canvas.clientWidth / SCALE));
    var h = Math.max(1, Math.round(canvas.clientHeight / SCALE));

    if (w === width && h === height) return;

    width = w;
    height = h;
    canvas.width = w;
    canvas.height = h;
  }

  function draw(time) {
    if (width === 0 || height === 0) return;

    var image = ctx.createImageData(width, height);
    var data = image.data;

    for (var y = 0; y < height; y++) {
      for (var x = 0; x < width; x++) {
        // A soft, slowly drifting gradient: a few sine waves over x, y and time.
        var value = 0.5
          + 0.28 * Math.sin(x * 0.14 + time * 0.9)
          + 0.18 * Math.sin(y * 0.11 - time * 0.7)
          + 0.14 * Math.sin((x + y) * 0.06 + time * 1.3);

        value = Math.max(0, Math.min(MAX_FILL, value));

        // Threshold against a 4x4 Bayer matrix for the dotted pattern.
        var threshold = (BAYER[(y % 4) * 4 + (x % 4)] + 0.5) / 16;
        var colour = value > threshold ? fg : bg;
        var i = (y * width + x) * 4;

        data[i] = colour[0];
        data[i + 1] = colour[1];
        data[i + 2] = colour[2];
        data[i + 3] = 255;
      }
    }

    ctx.putImageData(image, 0, 0);
  }

  function loop(now) {
    frame = requestAnimationFrame(loop);

    if (now - lastDraw < FRAME_MS) return;

    lastDraw = now;
    draw(now / 1000);
  }

  function start() {
    if (frame !== null) return;

    frame = requestAnimationFrame(loop);
  }

  function stop() {
    if (frame === null) return;

    cancelAnimationFrame(frame);
    frame = null;
  }

  function update() {
    resize();

    if (reducedMotion.matches) {
      stop();
      draw(0);
      return;
    }

    start();
  }

  update();

  window.addEventListener("resize", update);
  reducedMotion.addEventListener("change", update);

  document.addEventListener("visibilitychange", function () {
    if (document.hidden) {
      stop();
    } else {
      update();
    }
  });
})();
