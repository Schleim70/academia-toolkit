let lang = "en";
const TXT = {
  de: { head: "Logos der Academia-Mods", size: "PNG-Größe", all: "Alle herunterladen", one: "PNG", svg: "SVG" },
  en: { head: "Academia mod logos", size: "PNG size", all: "Download all", one: "PNG", svg: "SVG" }
};
const $ = id => document.getElementById(id);

function save(blob, name) {
  const a = document.createElement("a");
  a.href = URL.createObjectURL(blob);
  a.download = name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(a.href), 2000);
}
const size = () => +$("size").value;
const png = async l => save(await logoPng(l, size()), `${l.file}-${size()}.png`);

function render() {
  const t = TXT[lang];
  document.documentElement.lang = lang;
  $("head").textContent = t.head;
  $("sizeLabel").textContent = t.size;
  $("all").textContent = t.all;
  $("lang").textContent = lang === "de" ? "English" : "Deutsch";
  $("grid").innerHTML = LOGOS.map((l, i) => `
    <article>
      <div class="big">${logoSvg(l, 168)}</div>
      <h2>${l[lang][0]}</h2>
      <p>${l[lang][1]}</p>
      <div class="foot">
        <span class="small">${logoSvg(l, 48)}${logoSvg(l, 32)}${logoSvg(l, 20)}</span>
        <button data-png="${i}">${t.one}</button><button data-svg="${i}">${t.svg}</button>
      </div>
    </article>`).join("");
}

$("grid").addEventListener("click", e => {
  const d = e.target.dataset;
  if (d.png) png(LOGOS[d.png]);
  if (d.svg) save(new Blob([logoSvg(LOGOS[d.svg], 512)], { type: "image/svg+xml" }), LOGOS[d.svg].file + ".svg");
});
$("all").addEventListener("click", async () => {
  for (const l of LOGOS) { await png(l); await new Promise(r => setTimeout(r, 250)); }
});
$("lang").addEventListener("click", () => { lang = lang === "de" ? "en" : "de"; render(); });
render();
