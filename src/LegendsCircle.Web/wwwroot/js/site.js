// Mobile navigation toggle.
(() => {
  const toggle = document.querySelector("[data-nav-toggle]");
  const nav = document.querySelector("[data-nav]");
  if (!toggle || !nav) return;

  const setOpen = (open) => {
    nav.classList.toggle("is-open", open);
    toggle.setAttribute("aria-expanded", String(open));
  };

  toggle.addEventListener("click", () => setOpen(!nav.classList.contains("is-open")));
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && nav.classList.contains("is-open")) {
      setOpen(false);
      toggle.focus();
    }
  });

  // Mark the current section in the main navigation.
  const path = window.location.pathname;
  nav.querySelectorAll(".site-nav__links a").forEach((link) => {
    const href = link.getAttribute("href");
    if (href && href !== "/" && path.startsWith(href)) {
      link.setAttribute("aria-current", "page");
    }
  });
})();

// On a narrow screen the sub navigation scrolls sideways: bring the current page into view.
document.querySelector('.subnav [aria-current="page"]')?.scrollIntoView({ block: "nearest", inline: "center" });
