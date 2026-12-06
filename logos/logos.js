// Alle Logos als SVG, gezeichnet auf 128 x 128.
// bg = Kachelfarbe, dark = dunkler Ton derselben Farbe. Glyphen sind weiss.
const badge = (dark, bg, inner) =>
  `<circle cx="93" cy="93" r="24" fill="${bg}"/><circle cx="93" cy="93" r="18" fill="${dark}"/>${inner}`;
const line = (d, w, c) =>
  `<path d="${d}" fill="none" stroke="${c}" stroke-width="${w}" stroke-linecap="round" stroke-linejoin="round"/>`;

const LOGOS = [
  {
    id: "fastforward", file: "AcademiaFastForward", bg: "#F07D1A", dark: "#8F4300",
    de: ["Fast Forward", "Spielzeit bis 100x beschleunigen"],
    en: ["Fast Forward", "Run the game at up to 100x"],
    draw: l => `<g fill="#fff" stroke="#fff" stroke-width="9" stroke-linejoin="round">
        <path d="M29 39 58 64 29 89Z"/><path d="M69 39 98 64 69 89Z"/></g>`
  },
  {
    id: "qol", file: "AcademiaQOL", bg: "#2E8FE0", dark: "#0E4779",
    de: ["QOL", "Alles reparieren, Events, schnelles Laden"],
    en: ["QOL", "Repair all, events, faster loading"],
    draw: l => `<rect x="25" y="20" width="78" height="88" rx="13" fill="#fff"/>
      <rect x="47" y="12" width="34" height="18" rx="7" fill="${l.dark}"/>
      ${line("M38 53 44 59 54 47", 5.5, l.bg)}<rect x="62" y="50" width="29" height="6" rx="3" fill="${l.bg}"/>
      ${line("M38 76 44 82 54 70", 5.5, l.bg)}<rect x="62" y="73" width="29" height="6" rx="3" fill="${l.bg}"/>
      ${line("M38 99 44 105 54 93", 5.5, l.bg)}<rect x="62" y="96" width="29" height="6" rx="3" fill="${l.bg}" opacity=".45"/>`
  },
  {
    id: "cheats", file: "AcademiaCheats", bg: "#2FA65A", dark: "#0F5429",
    de: ["Cheats", "Geld, Prestige und Forschung nach Wunsch"],
    en: ["Cheats", "Money, prestige and research as you like"],
    draw: l => `<circle cx="59" cy="59" r="38" fill="#fff"/>
      ${line("M72 48C69 42 49 41 48 51 47 62 72 56 72 68 71 78 50 77 46 70M59 35V83", 7, l.bg)}
      ${badge(l.dark, l.bg, line("M93 84V102M84 93H102", 6, "#fff"))}`
  },
  {
    id: "toolkit", file: "AcademiaToolkit", bg: "#3F7363", dark: "#1F3F35",
    de: ["Academia Toolkit", "Fast Forward, QOL und Cheats zusammen"],
    en: ["Academia Toolkit", "Fast Forward, QOL and Cheats together"],
    draw: l => `<rect x="14" y="16" width="52" height="52" rx="13" fill="#F07D1A"/>
      <g fill="#fff" stroke="#fff" stroke-width="4" stroke-linejoin="round"><path d="M26 31 38 42 26 53Z"/><path d="M42 31 54 42 42 53Z"/></g>
      <rect x="62" y="16" width="52" height="52" rx="13" fill="#2E8FE0"/>
      ${line("M76 43 85 52 101 33", 7, "#fff")}
      <rect x="38" y="60" width="52" height="52" rx="13" fill="#2FA65A" stroke="${l.bg}" stroke-width="5"/>
      <circle cx="64" cy="86" r="16" fill="#fff"/>${line("M69 80C68 76 59 76 59 81 59 86 69 84 69 89 68 94 60 93 59 91M64 74V98", 3.4, "#2FA65A")}`
  },
  {
    id: "menu", file: "AcademiaMenu", bg: "#3F7363", dark: "#1F3F35",
    de: ["Menü-Button", "Öffnet alle installierten Mods im Spiel"],
    en: ["Menu button", "Opens every installed mod in the game"],
    draw: l => `<path d="M35 64V86C35 99 93 99 93 86V64L64 78Z" fill="#fff" fill-opacity=".78"/>
      <path d="M64 30 112 53 64 76 16 53Z" fill="#fff" stroke="#fff" stroke-width="4" stroke-linejoin="round"/>
      ${line("M108 55V80", 5, "#F2C14B")}<circle cx="108" cy="85" r="6" fill="#F2C14B"/>`
  }
];

// plain = ohne Kachel (fuer den runden Button im Spiel)
function logoSvg(l, size, plain) {
  return `<svg xmlns="http://www.w3.org/2000/svg" width="${size}" height="${size}" viewBox="0 0 128 128">` +
    (plain ? "" : `<rect width="128" height="128" rx="28" fill="${l.bg}"/>`) + l.draw(l) + `</svg>`;
}

function logoPng(l, size, plain) {
  return new Promise((ok, fail) => {
    const img = new Image();
    img.onload = () => {
      const c = document.createElement("canvas");
      c.width = c.height = size;
      c.getContext("2d").drawImage(img, 0, 0, size, size);
      c.toBlob(b => b ? ok(b) : fail(new Error("PNG fehlgeschlagen")), "image/png");
    };
    img.onerror = fail;
    img.src = "data:image/svg+xml;charset=utf-8," + encodeURIComponent(logoSvg(l, size, plain));
  });
}
