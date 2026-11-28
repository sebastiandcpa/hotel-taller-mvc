export const el = (id) => document.getElementById(id);

export async function api(url, data) {
    const options = { headers: { Accept: "application/json" }, cache: "no-store" };
    if (data !== undefined) {
        options.method = "POST";
        options.headers["Content-Type"] = "application/json";
        options.headers["X-CSRF-TOKEN"] = document.querySelector('main input[name="__RequestVerificationToken"]').value;
        options.body = JSON.stringify(data);
    }
    const response = await fetch(url, options);
    const payload = await response.json().catch(() => null);
    if (!response.ok) {
        const message = response.status === 401 ? "La sesión expiró. Inicia sesión nuevamente." :
            "No se pudo completar la operación. Intenta otra vez.";
        throw new Error(payload?.mensaje ?? message);
    }
    return payload;
}

export function feedback(message, type = "error", focus = false) {
    const box = el("feedback");
    box.textContent = message;
    box.dataset.type = type;
    box.hidden = !message;
    if (focus && message) box.focus();
}

export function button(label, activate, className = "quiet") {
    const control = document.createElement("button");
    control.type = "button";
    control.textContent = label;
    control.className = className;
    control.addEventListener("click", activate);
    return control;
}

export function row(values) {
    const line = document.createElement("tr");
    for (const value of values) {
        const cell = line.insertCell();
        if (value instanceof Node) cell.append(value);
        else cell.textContent = value;
    }
    return line;
}

export function emptyRow(columns, message) {
    const line = row([message]);
    line.cells[0].colSpan = columns;
    line.cells[0].className = "muted";
    return line;
}

export function submissionId() {
    const bytes = crypto.getRandomValues(new Uint8Array(16));
    bytes[6] = (bytes[6] & 15) | 64;
    bytes[8] = (bytes[8] & 63) | 128;
    const digits = Array.from(bytes, value => value.toString(16).padStart(2, "0")).join("");
    return [digits.slice(0, 8), digits.slice(8, 12), digits.slice(12, 16),
        digits.slice(16, 20), digits.slice(20)].join("-");
}
