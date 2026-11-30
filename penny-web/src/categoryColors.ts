import { es } from "./locales/es";

// The index is stored by the API. Keep existing colors in the same order.
export const categoryColors = [
  "#2563eb", "#047857", "#b45309", "#7e22ce", "#be185d",
  "#0e7490", "#b91c1c", "#4d7c0f", "#4338ca", "#475569",
  "#c2410c", "#1e3a5f",
].map((value, index) => ({ value, name: es.category.colorNames[index] }));

export function categoryColorValue(color: number | null | undefined) {
  return (color == null ? undefined : categoryColors[color]?.value) ?? "#475569";
}
