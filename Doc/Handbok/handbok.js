"use strict";

const labels = {
  sv: ["Förstora bild", "Stäng bilden"],
  en: ["Enlarge image", "Close image"],
  es: ["Ampliar imagen", "Cerrar imagen"]
}[document.documentElement.lang] || ["Zoom", "Close"];

const nav = document.querySelector("nav");
const list = nav.querySelector("ul");

const menu = document.createElement("details");
const summary = document.createElement("summary");
const title = nav.querySelector("h2");
summary.textContent = title.textContent;
menu.append(summary);
nav.append(menu);
const narrow = matchMedia("(max-width: 860px)");
function arrangeMenu() {
  title.hidden = narrow.matches;
  menu.hidden = !narrow.matches;
  menu.open = false;
  (narrow.matches ? menu : nav).append(list);
}
arrangeMenu();
narrow.addEventListener("change", arrangeMenu);
list.addEventListener("click", event => {
  if (event.target.closest("a")) menu.open = false;
});
function highlightSection() {
  for (const link of list.querySelectorAll("a")) {
    if (link.hash === (location.hash || "#oversikt")) link.setAttribute("aria-current", "location");
    else link.removeAttribute("aria-current");
  }
}
highlightSection();
window.addEventListener("hashchange", highlightSection);

const viewer = document.createElement("dialog");
const full = document.createElement("img");
const closeButton = document.createElement("button");
closeButton.textContent = "×";
closeButton.setAttribute("aria-label", labels[1]);
viewer.append(full, closeButton);
document.body.append(viewer);
viewer.addEventListener("click", () => viewer.close());

for (const link of document.querySelectorAll("figure a.zoom")) {
  const image = link.querySelector("img");
  if (!image || !viewer.showModal) continue;
  link.setAttribute("aria-label", labels[0] + " – " + image.alt);
  link.setAttribute("aria-haspopup", "dialog");
  link.addEventListener("click", event => {
    if (event.ctrlKey || event.shiftKey || event.metaKey || event.altKey) return;
    event.preventDefault();
    full.src = image.currentSrc || image.src;
    full.alt = image.alt;
    viewer.scrollLeft = 0;
    viewer.setAttribute("aria-label", image.alt);
    viewer.showModal();
  });
}
