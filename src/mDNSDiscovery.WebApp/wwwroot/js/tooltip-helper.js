// Bootstrap tooltip helper functions

const selector = '[data-bs-toggle="tooltip"]';

export function initializeTooltips() {
    document.querySelectorAll(selector).forEach(el => bootstrap.Tooltip.getOrCreateInstance(el));
}

export function disposeTooltips() {
    document.querySelectorAll(selector).forEach(el => bootstrap.Tooltip.getInstance(el)?.dispose());
}
