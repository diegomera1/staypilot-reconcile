// Training page only. Store identifiers of synthetic, eligible examples. No HTTP writes.
const panel = document.querySelector("[data-review]");
const { property, batch } = document.body.dataset;
const allowed = new Map(
  [
    ...document.getElementById("permitted").content.querySelectorAll("span"),
  ].map((item) => [
    item.dataset.reference,
    {
      reference: item.dataset.reference,
      reason: item.dataset.reason,
      differenceCents: Number(item.dataset.cents),
    },
  ]),
);
const key = ["training-v1", property, batch].join(".");
const selected = new Set();
const buttons = [...document.querySelectorAll("[data-flag]")];
const save = document.querySelector("#save");
const list = document.querySelector("#items");
const status = document.querySelector("#explain");
const count = document.querySelector("#count");
function volatileMode() {
  panel.querySelector("small").textContent =
    "Storage is off. Save before navigating.";
}
try {
  const stored = JSON.parse(sessionStorage.getItem(key) ?? "[]");
  if (Array.isArray(stored))
    for (const value of stored) if (allowed.has(value)) selected.add(value);
} catch {
  volatileMode();
}

function toggle(reference, restoreFocus = false) {
  if (!allowed.has(reference)) return;
  if (selected.has(reference)) selected.delete(reference);
  else selected.add(reference);
  try {
    sessionStorage.setItem(key, JSON.stringify([...selected]));
  } catch {
    volatileMode();
  }
  draw();
  if (restoreFocus)
    (list.querySelector("button") ?? document.getElementById("follow")).focus();
}

function draw() {
  count.textContent = String(selected.size);
  save.disabled = !selected.size;
  status.textContent = !allowed.size
    ? "There are no exceptions to flag."
    : selected.size
      ? "Ready for human review. The original report stays unchanged."
      : "Flag an exception to include it in a private review note.";
  list.replaceChildren();
  for (const ref of selected) {
    const item = document.createElement("li");
    const button = document.createElement("button");
    button.type = "button";
    button.setAttribute("aria-label", "Remove " + ref);
    button.textContent = "Remove";
    button.addEventListener("click", () => toggle(ref, true));
    item.append(ref, button);
    list.append(item);
  }
  for (const btn of buttons) {
    const on = selected.has(btn.dataset.flag);
    btn.setAttribute("aria-pressed", String(on));
    btn.textContent = on ? "Flagged ✓" : "Flag for review";
    btn.hidden = false;
  }
}
for (const btn of buttons)
  btn.addEventListener("click", () => toggle(btn.dataset.flag));
save.addEventListener("click", () => {
  if (!selected.size) return;
  const note = {
    purpose: "Training review only. No payment action.",
    property,
    scenario: batch,
    currency: "USD",
    items: [...selected].sort().map((reference) => allowed.get(reference)),
  };
  const link = document.createElement("a");
  const url = URL.createObjectURL(
    new Blob([JSON.stringify(note, null, 2) + "\n"], {
      type: "application/json",
    }),
  );
  link.href = url;
  link.download = property + "-" + batch + "-follow-up.json";
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 5000);
});
document.getElementById("follow").tabIndex = -1;
window.addEventListener("pageshow", (event) => {
  if (event.persisted) location.reload();
});
panel.hidden = false;
draw();
