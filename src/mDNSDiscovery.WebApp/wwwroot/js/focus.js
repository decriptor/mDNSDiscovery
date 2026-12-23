// Blazor can focus an element it holds a reference to; this is for one that another component rendered.
export function focusById(id, preventScroll) {
  document.getElementById(id)?.focus({ preventScroll });
}
