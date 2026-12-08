import type { components } from './schema'

type Schemas = components['schemas']

/**
 * Fehlerrumpf der API (ADR 0113): jede Antwort mit 4xx oder 5xx ist ProblemDetails, bei Eingabefehlern mit `errors` je Feld.
 * Bewusst ohne Laufzeit-Abhängigkeit, damit auch der Kundenbereich die Hilfen ohne den Team-Client nutzen kann.
 */
export type Problem = Schemas['ProblemDetails'] & Pick<Schemas['HttpValidationProblemDetails'], 'errors'>

/** Der Fehlerrumpf, wenn es einer ist; sonst `undefined` (Netzwerkfehler, leere Antwort). */
export function problemOf(error: unknown): Problem | undefined {
  return error && typeof error === 'object' ? (error as Problem) : undefined
}

/** Feldfehler einer ValidationProblem-Antwort (HTTP 400), Schlüssel in camelCase; leer, wenn es keine gibt. */
export function fieldErrors(error: unknown): Record<string, string[]> {
  return problemOf(error)?.errors ?? {}
}

/** Text für die Meldung: alle Feldfehler, sonst `detail`, sonst `title`, sonst der Ersatztext. */
export function problemText(error: unknown, fallback: string): string {
  const problem = problemOf(error)
  if (problem?.errors) return Object.values(problem.errors).flat().join(' ')
  return problem?.detail ?? problem?.title ?? fallback
}
