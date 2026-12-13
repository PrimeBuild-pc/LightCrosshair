{
  const demo = document.querySelector(".demo");
  const sight = demo.querySelector(".sight");
  const toggle = demo.querySelector(".demo-toggle");
  const targetTrack = sight.querySelector(".target-track");
  const target = sight.querySelector(".target");
  const aim = sight.querySelector(".aim-track");
  const reticle = sight.querySelector(".reticle");
  const impact = sight.querySelector(".impact");
  const tracer = sight.querySelector(".tracer");

  const routes = [
    { entry: [-42, 28], sighting: [-28, 12], lock: [-12, 6], color: "#ffc46e" },
    { entry: [42, 8], sighting: [31, -15], lock: [12, -21], color: "#91f3ff" },
    { entry: [-5, -43], sighting: [5, -28], lock: [22, -9], color: "#ffa493" },
  ];
  const cycleLength = 4000;
  let visible = false;
  let paused = false;
  let activeAnimations = [];
  let nextRoute = 0;
  let timer;

  function move([x, y], offset) {
    return { transform: `translate(${x}%, ${y}%)`, offset };
  }

  function playCycle() {
    activeAnimations.forEach((effect) => effect.cancel());
    const { entry, sighting, lock, color } = routes[nextRoute];
    nextRoute = (nextRoute + 1) % routes.length;
    sight.style.setProperty("--lock-color", color);

    const tracerX = (lock[0] / 100) * sight.clientWidth;
    const tracerY = (lock[1] / 100 - 0.48) * sight.clientHeight;
    tracer.style.width = `${Math.hypot(tracerX, tracerY)}px`;
    tracer.style.rotate = `${Math.atan2(tracerY, tracerX)}rad`;

    function animate(element, frames) {
      return element.animate(frames, { duration: cycleLength, fill: "both" });
    }

    activeAnimations = [
      animate(targetTrack, [move(entry, 0), move(sighting, 0.30), move(lock, 0.61), move(lock, 1)]),
      animate(aim, [move([0, 0], 0), move([0, 0], 0.16), move(sighting, 0.37), move(lock, 0.63),
        move(lock, 0.79), move([0, 0], 0.97)]),
      animate(target, [
        { opacity: 0, offset: 0 }, { opacity: 1, offset: 0.11 },
        { opacity: 1, offset: 0.68 }, { opacity: 0, offset: 0.76 },
      ]),
      animate(impact, [
        { opacity: 0, transform: "scale(.3)", offset: 0 },
        { opacity: 0, transform: "scale(.3)", offset: 0.679 },
        { opacity: 1, transform: "scale(.5)", offset: 0.69 },
        { opacity: 0, transform: "scale(2.4)", offset: 0.83 },
      ]),
      animate(tracer, [
        { opacity: 0, offset: 0 }, { opacity: 0, offset: 0.674 },
        { opacity: 0.9, offset: 0.681 }, { opacity: 0, offset: 0.723 },
      ]),
      animate(reticle, [
        { color: "#dbffab", offset: 0 }, { color: "#dbffab", offset: 0.49 },
        { color, offset: 0.58 }, { color, scale: "1", offset: 0.673 },
        { color, scale: "0.81", offset: 0.689 }, { color, scale: "1", offset: 0.744 },
        { color: "#dbffab", offset: 0.85 },
      ]),
    ];
    for (const part of reticle.children) {
      const isCenter = part.matches("b");
      activeAnimations.push(animate(part, [
        { opacity: 1, offset: 0 }, { opacity: 1, offset: 0.48 },
        { opacity: isCenter ? 1 : 0, offset: 0.57 },
        { opacity: isCenter ? 1 : 0, offset: 0.77 },
        { opacity: 1, offset: 0.87 },
      ]));
    }
    activeAnimations.push(animate(reticle.querySelector(".lock-ring"), [
      { opacity: 0, scale: "1.5", offset: 0 },
      { opacity: 0, scale: "1.5", offset: 0.46 },
      { opacity: 1, scale: "1", offset: 0.58 },
      { opacity: 1, scale: "1", offset: 0.76 },
      { opacity: 0, scale: "1.2", offset: 0.83 },
    ]));
    timer = setTimeout(playCycle, cycleLength);
  }

  function sync() {
    clearTimeout(timer);
    activeAnimations.forEach((effect) => effect.cancel());
    activeAnimations = [];
    toggle.hidden = !siteMotion.enabled;
    toggle.textContent = paused ? "Play demo" : "Pause demo";
    if (!paused && siteMotion.enabled && visible && !document.hidden) playCycle();
  }

  toggle.addEventListener("click", () => {
    paused = !paused;
    sync();
  });
  demo.addEventListener("change", () => {
    paused = true;
    sync();
  });
  siteMotion.onChange(sync);
  document.addEventListener("visibilitychange", sync);
  new IntersectionObserver(([entry]) => {
    visible = entry.isIntersecting;
    sync();
  }, { threshold: 0.22 }).observe(sight);
  sync();

  const metrics = document.querySelector(".metrics");
  let metricsVisible = false;
  let metricsStarted = false;

  function startMetrics() {
    if (!metricsVisible || metricsStarted || !siteMotion.enabled) return;
    metricsStarted = true;
    observer.disconnect();

    const values = [...metrics.querySelectorAll(".metric-value")].map((element) => ({
      element,
      from: Number(element.dataset.from),
      to: Number(element.dataset.to),
      precision: Number(element.dataset.precision),
      unit: element.dataset.unit,
    }));
    const started = performance.now();

    function update(now) {
      const progress = !siteMotion.enabled ? 1 : Math.min(Math.max(0, now - started) / 1550, 1);
      const eased = 1 - (1 - progress) ** 2.4;
      for (const { element, from, to, precision, unit } of values) {
        const value = from + (to - from) * eased;
        const display = from > to && progress < 1 ? Math.max(value, 10 ** -precision) : value;
        element.textContent = `${display.toFixed(precision)}${unit}`;
      }
      if (progress < 1) requestAnimationFrame(update);
      else metrics.classList.add("metrics-settled");
    }

    requestAnimationFrame(update);
  }

  const observer = new IntersectionObserver(([entry]) => {
    metricsVisible = entry.isIntersecting;
    startMetrics();
  }, { threshold: 0.25 });
  observer.observe(metrics);
  siteMotion.onChange(startMetrics);
}
