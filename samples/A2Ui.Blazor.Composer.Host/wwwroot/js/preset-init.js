const searchParams = new URLSearchParams(window.location.search);
const rawPreset = searchParams.get("preset");
const preset =
  typeof rawPreset === "string" && rawPreset.trim().toLowerCase() === "composer"
    ? "composer"
    : "fluent2";

document.documentElement.setAttribute("data-a2ui-preset", preset);

const hostStyles = document.querySelector('link[href="css/host.css"]');

if (preset === "composer" && !document.querySelector('link[href$="a2ui-composer.css"]')) {
  const link = document.createElement("link");
  link.rel = "stylesheet";
  link.href = "_content/Blazejewicz.A2Ui.Blazor/css/a2ui-composer.css";
  hostStyles.parentNode.insertBefore(link, hostStyles);
}

const rawCatalog = searchParams.get("catalog");
const useSampleCatalog =
  typeof rawCatalog === "string" && rawCatalog.trim().toLowerCase() === "sample";

if (useSampleCatalog && !document.querySelector('link[href$="sample-custom-catalog.css"]')) {
  const sampleLink = document.createElement("link");
  sampleLink.rel = "stylesheet";
  sampleLink.href = "_content/A2Ui.CustomCatalog.Sample.Blazor/css/sample-custom-catalog.css";
  hostStyles.parentNode.insertBefore(sampleLink, hostStyles);
}
