// Ventana de emparejamiento: dibuja lo que le envía el servidor (C#) por WebView2.
//
// Mensajes que recibe (JSON):
//   { type: "code", qr: "data:image/png;base64,…", link: "stdesk://…", expiresAt: 1767300000000 }
//   { type: "paired", deviceName: "POCO F5 Pro" }
// Mensaje que envía: { type: "ready" } al cargar, para que el servidor le mande el estado actual.
"use strict";

const webview = window.chrome && window.chrome.webview;

const qrCard = document.querySelector(".qr-card");
const qr = document.getElementById("qr");
const link = document.getElementById("link");
const copy = document.getElementById("copy");
const timerBar = document.getElementById("timer-bar");
const timerText = document.getElementById("timer-text");
const deviceName = document.getElementById("device-name");

const LIFETIME_MS = 5 * 60 * 1000;
const LOW_TIME_MS = 60 * 1000;

let expiresAt = 0;
let timer = 0;

function show(state) {
  for (const section of document.querySelectorAll(".state")) {
    section.classList.toggle("is-visible", section.dataset.state === state);
  }
}

function formatRemaining(milliseconds) {
  const seconds = Math.max(0, Math.ceil(milliseconds / 1000));
  return `${Math.floor(seconds / 60)}:${String(seconds % 60).padStart(2, "0")}`;
}

function tick() {
  const remaining = expiresAt - Date.now();
  timerText.textContent = formatRemaining(remaining);
  timerBar.style.transform = `scaleX(${Math.max(0, Math.min(1, remaining / LIFETIME_MS))})`;
  timerBar.classList.toggle("is-low", remaining < LOW_TIME_MS);
  // Al caducar, el servidor envía otro código enseguida; mientras, el QR viejo se ve apagado.
  qrCard.classList.toggle("is-expired", remaining <= 0);
}

function showCode(message) {
  qr.src = message.qr;
  link.value = message.link;
  expiresAt = message.expiresAt;
  copy.textContent = "Copiar";
  copy.classList.remove("is-done");
  clearInterval(timer);
  tick();
  timer = setInterval(tick, 250);
  show("code");
}

function showPaired(message) {
  clearInterval(timer);
  deviceName.textContent = message.deviceName;
  show("paired");
}

copy.addEventListener("click", async () => {
  try {
    await navigator.clipboard.writeText(link.value);
  } catch {
    // Sin permiso de portapapeles: se selecciona el texto para copiarlo con Ctrl+C.
    link.select();
    return;
  }
  copy.textContent = "¡Copiado!";
  copy.classList.add("is-done");
  setTimeout(() => {
    copy.textContent = "Copiar";
    copy.classList.remove("is-done");
  }, 1800);
});

if (webview) {
  webview.addEventListener("message", (event) => {
    const message = event.data;
    if (message.type === "code") showCode(message);
    else if (message.type === "paired") showPaired(message);
  });
  webview.postMessage({ type: "ready" });
} else {
  // Abierto en un navegador normal (para retocar el diseño): datos de ejemplo.
  showCode({
    qr: "data:image/svg+xml,<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 10 10'><rect width='10' height='10' fill='%23eee'/></svg>",
    link: "stdesk://pair?v=1&h=192.168.1.20&p=8765&c=EJEMPLO&fp=EJEMPLO",
    expiresAt: Date.now() + LIFETIME_MS,
  });
}
