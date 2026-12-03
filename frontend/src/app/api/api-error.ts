import { HttpErrorResponse } from '@angular/common/http';

export const conflictMessage = 'This ticket changed. Refresh to see the latest.';

export function isConflict(error: unknown): boolean {
  return error instanceof HttpErrorResponse && error.status === 409;
}

/** Retry-After in whole minutes (at least 1), or null when the header is missing. */
export function retryAfterMinutes(error: HttpErrorResponse): number | null {
  const seconds = Number(error.headers?.get('Retry-After'));
  return Number.isFinite(seconds) && seconds > 0 ? Math.max(1, Math.ceil(seconds / 60)) : null;
}

/** Turns an API failure into a sentence a person can act on. */
export function apiErrorMessage(error: unknown, fallback = 'Something went wrong. Try again.') {
  if (!(error instanceof HttpErrorResponse)) return fallback;
  switch (error.status) {
    case 0:
      return "We couldn't reach the server. Check your connection and try again.";
    case 400: {
      const first = Object.values(error.error?.errors ?? {})[0];
      return (Array.isArray(first) && first[0]) || error.error?.title || fallback;
    }
    case 401:
      return 'Your session ended. Start a new one to continue.';
    case 403:
      return "You can't do that with this ticket.";
    case 404:
      return "We couldn't find that.";
    case 409:
      return conflictMessage;
    case 429: {
      const minutes = retryAfterMinutes(error);
      return `Lots of people are trying the demo right now. Try again ${
        minutes ? `in about ${minutes} minute${minutes === 1 ? '' : 's'}` : 'in a little while'
      }.`;
    }
    default:
      return fallback;
  }
}
