const displayDemo = document.querySelector("[data-display]");
const displayControls = displayDemo.querySelector("[data-display-controls]");
const reveal = displayDemo.querySelector("#vibrance-reveal");
const playProfile = displayDemo.querySelector("[data-display-play]");
const fpsOption = displayDemo.querySelector("[data-fps-option]");
let frame = 0;
let watched = false;
let displayVisible = false;

function showProfile(value) {
  reveal.value = Math.round(value);
  displayDemo.style.setProperty("--reveal", `${value}%`);
  displayDemo.toggleAttribute("data-edge", value === 0 || value === 100);
}

function stopProfile() {
  cancelAnimationFrame(frame);
  frame = 0;
}

function switchProfile() {
  stopProfile();
  watched = true;
  if (!siteMotion.enabled) {
    showProfile(Number(reveal.value) === 100 ? 0 : 100);
    return;
  }
  showProfile(0);
  const started = performance.now();

  function animate(now) {
    const progress = Math.max(0, Math.min(1, (now - started - 420) / 1400));
    showProfile(100 * (progress * progress * (3 - 2 * progress)));
    frame = progress < 1 ? requestAnimationFrame(animate) : 0;
  }

  frame = requestAnimationFrame(animate);
}

function updateProfileButton() {
  playProfile.textContent = siteMotion.enabled ? "Replay profile switch" : "Switch profile";
  if (!siteMotion.enabled) stopProfile();
  else if (displayVisible && !document.hidden && !watched) switchProfile();
}

reveal.addEventListener("input", () => {
  watched = true;
  stopProfile();
  showProfile(Number(reveal.value));
});
playProfile.addEventListener("click", switchProfile);
fpsOption.addEventListener("change", () => {
  displayDemo.querySelector("[data-display-fps]").hidden = !fpsOption.checked;
});
new IntersectionObserver(([entry]) => {
  displayVisible = entry.intersectionRatio >= 0.5;
  if (!displayVisible) stopProfile();
  else updateProfileButton();
}, { threshold: 0.5 }).observe(displayDemo.querySelector(".display-screen"));
document.addEventListener("visibilitychange", () => {
  if (document.hidden) stopProfile();
  else updateProfileButton();
});
siteMotion.onChange(updateProfileButton);
displayControls.hidden = false;
updateProfileButton();
