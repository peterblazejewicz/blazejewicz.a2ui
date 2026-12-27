const rawPreset = new URLSearchParams(window.location.search).get("preset");
const preset =
  typeof rawPreset === "string" && rawPreset.trim().toLowerCase() === "composer"
    ? "composer"
    : "fluent2";

document.documentElement.setAttribute("data-a2ui-preset", preset);

if (preset === "composer" && !document.querySelector('link[href$="a2ui-composer.css"]')) {
  const link = document.createElement("link");
  link.rel = "stylesheet";
  link.href = "_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css";

  const hostStyles = document.querySelector('link[href="css/host.css"]');
  if (hostStyles && hostStyles.parentNode) {
    hostStyles.parentNode.insertBefore(link, hostStyles);
  } else {
    document.head.appendChild(link);
  }
}
