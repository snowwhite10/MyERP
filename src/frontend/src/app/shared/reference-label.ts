/**
 * "code · name" of a saved master-data reference (supplier, item, warehouse); only the code when MD has no name. When MD has no
 * label at all (null from the API, e.g. an older server), `#id` is shown so the row still identifies the reference (ADR-233).
 */
export function savedReferenceLabel(code: string | null | undefined, name: string | null | undefined, id: number): string {
  if (!code) return `#${id}`;
  return name ? `${code} · ${name}` : code;
}
