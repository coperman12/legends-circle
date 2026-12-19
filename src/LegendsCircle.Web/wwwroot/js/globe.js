// Globe of upcoming experiences. The list on the page is the real content; this is a second way into it.
(() => {
  const host = document.querySelector("[data-globe]");
  const data = document.getElementById("globe-pins");
  if (!host || !data) return;

  const pins = JSON.parse(data.textContent);
  const canvas = document.createElement("canvas");
  if (!pins.length || !(canvas.getContext("webgl2") || canvas.getContext("webgl"))) {
    host.remove();
    return;
  }

  const token = (name) => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
  const still = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  const loadLibrary = () => new Promise((resolve, reject) => {
    const script = document.createElement("script");
    script.src = host.dataset.library;
    script.onload = resolve;
    script.onerror = reject;
    document.head.append(script);
  });

  // Close cities share one visible label; the others show theirs on hover.
  const labelled = [];
  pins.forEach((pin) => {
    const near = labelled.some((other) => Math.hypot(other.lat - pin.lat, (other.lng - pin.lng) * 0.7) < 14);
    pin.crowded = near && !pin.current;
    if (!pin.crowded) labelled.push(pin);
  });

  const pinElement = (pin) => {
    const link = document.createElement("a");
    link.className = `globe-pin${pin.current ? " is-current" : ""}${pin.crowded ? " is-crowded" : ""}`;
    link.href = pin.url;
    link.tabIndex = -1;
    const label = document.createElement("span");
    label.dir = "auto";
    label.textContent = pin.name;
    link.append(label);
    return link;
  };

  const draw = async () => {
    const [land] = await Promise.all([fetch(host.dataset.land).then((r) => r.json()), loadLibrary()]);
    const size = () => Math.min(host.clientWidth, 560);
    const globe = new Globe(host, { animateIn: !still })
      .width(size())
      .height(size())
      .backgroundColor("rgba(0,0,0,0)")
      .atmosphereColor(token("--gold-300"))
      .atmosphereAltitude(0.14)
      .hexPolygonsData(land.features)
      .hexPolygonResolution(3)
      .hexPolygonMargin(0.35)
      .hexPolygonUseDots(true)
      .hexPolygonColor(() => token("--chalk-300"))
      .htmlElementsData(pins)
      .htmlElement(pinElement)
      .htmlElementVisibilityModifier((element, visible) => element.classList.toggle("is-hidden", !visible));

    globe.globeMaterial().color.set(token("--pitch-800"));
    // The chosen city, or Europe and Africa, where most pins are.
    const chosen = pins.find((pin) => pin.current);
    globe.pointOfView({ lat: chosen ? chosen.lat * 0.6 : 24, lng: chosen ? chosen.lng : 2, altitude: 1.9 });

    const controls = globe.controls();
    controls.enableZoom = false;
    controls.enablePan = false;
    controls.autoRotate = !still && !chosen;
    controls.autoRotateSpeed = 0.6;
    controls.addEventListener("start", () => { controls.autoRotate = false; });
    // Vertical swipes keep scrolling the page.
    globe.renderer().domElement.style.touchAction = "pan-y";

    new ResizeObserver(() => globe.width(size()).height(size())).observe(host);
    new IntersectionObserver(([entry]) => (entry.isIntersecting ? globe.resumeAnimation() : globe.pauseAnimation())).observe(host);
    host.classList.add("is-ready");
  };

  draw().catch(() => host.remove());
})();
