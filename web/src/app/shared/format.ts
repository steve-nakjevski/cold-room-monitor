// Numbers and dates look the same for everybody, whatever language the browser is set to.

const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];

export function temperature(value: number): string {
  const text = Math.abs(value).toFixed(1);
  return value < 0 && text !== '0.0' ? `\u2212${text}` : text;
}

export function spokenTemperature(value: number): string {
  return temperature(value).replace('\u2212', 'minus ');
}

export function time(at: Date): string {
  return `${twoDigits(at.getHours())}:${twoDigits(at.getMinutes())}`;
}

export function timeWithSeconds(at: Date): string {
  return `${time(at)}:${twoDigits(at.getSeconds())}`;
}

export function dayAndTime(at: Date, now: Date): string {
  if (at.toDateString() === now.toDateString()) {
    return `Today ${time(at)}`;
  }

  const day = `${at.getDate()} ${months[at.getMonth()]}`;
  return at.getFullYear() === now.getFullYear()
    ? `${day} ${time(at)}`
    : `${day} ${at.getFullYear()} ${time(at)}`;
}

function twoDigits(value: number): string {
  return String(value).padStart(2, '0');
}
