const TIME_ZONE_SUFFIX = /(?:z|[+-]\d{2}:\d{2})$/i;

export function formatStructuredLearningLocalTime(
  value: string,
  locale: string,
): string {
  const utcValue = TIME_ZONE_SUFFIX.test(value) ? value : `${value}Z`;
  return new Date(utcValue).toLocaleTimeString(locale, {
    hour: '2-digit',
    minute: '2-digit',
  });
}
