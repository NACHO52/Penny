import type { es } from "./locales/es";

const movementDateFormat = new Intl.DateTimeFormat("es-AR", {
  day: "2-digit",
  month: "2-digit",
  year: "numeric",
  timeZone: "UTC",
});

export function formatMovementDate(date: string) {
  return movementDateFormat.format(new Date(date));
}

export type Movement = {
  id: number;
  movementDate: string;
  description: string;
  categoryId: number | null;
  subcategoryId: number | null;
  type: keyof typeof es.movement.types;
  amount: number;
  exactAmount: string;
};
