import { api, button, el, emptyRow, feedback, row, submissionId } from "./comun.js";

const operario = el("requerimiento").dataset.operario;
const detalle = new Map();
let solicitud = submissionId();
let guardando = false;

function mostrarDetalle() {
    const lines = Array.from(detalle.values(), item => row([operario, item.codigo, item.nombre,
        item.marca, item.cantidad, button("Eliminar", () => {
            detalle.delete(item.id);
            actualizarDetalle();
            feedback("");
        })]));
    el("requerimiento-detalle").replaceChildren(...(lines.length ? lines : [emptyRow(6, "Aún no has agregado materiales.")]));
    el("limpiar").disabled = guardando || (detalle.size === 0 && el("catalogo").hidden);
    el("generar").disabled = guardando || detalle.size === 0;
}

function actualizarDetalle() {
    solicitud = submissionId();
    mostrarDetalle();
}

el("consultar-materiales").addEventListener("click", async event => {
    const trigger = event.currentTarget;
    trigger.disabled = true;
    feedback("");
    try {
        const catalogo = await api("/api/requerimientos/materiales");
        const lines = catalogo.map(item => {
            const quantity = document.createElement("input");
            quantity.type = "number";
            quantity.min = "1";
            quantity.max = "9999";
            quantity.value = detalle.get(item.id)?.cantidad ?? 1;
            quantity.required = true;
            quantity.className = "quantity";
            quantity.setAttribute("aria-label", "Cantidad de " + item.nombre);
            return row([item.codigo, item.nombre, item.marca, quantity, button("Agregar", () => {
                if (!quantity.reportValidity()) return;
                detalle.set(item.id, { ...item, cantidad: Number(quantity.value) });
                actualizarDetalle();
                feedback("");
            })]);
        });
        el("materiales").replaceChildren(...(lines.length ? lines : [emptyRow(5, "El catálogo está vacío.")]));
        el("catalogo").hidden = false;
        mostrarDetalle();
    } catch (error) { feedback(error.message); }
    finally { trigger.disabled = false; }
});

el("limpiar").addEventListener("click", () => {
    detalle.clear();
    el("catalogo").hidden = true;
    actualizarDetalle();
    feedback("");
});

el("generar").addEventListener("click", async () => {
    const draft = el("requerimiento-borrador");
    guardando = true;
    draft.inert = true;
    mostrarDetalle();
    feedback("");
    try {
        const materiales = Array.from(detalle.values(), item => ({ materialId: item.id, cantidad: item.cantidad }));
        const saved = await api("/api/requerimientos", { solicitud, materiales });
        feedback("Requerimiento generado con el Nro. " + saved.numero + ".", "success", true);
        el("generar").hidden = true;
        el("limpiar").hidden = true;
    } catch (error) {
        guardando = false;
        draft.inert = false;
        mostrarDetalle();
        feedback(error.message, "error", true);
    }
});
mostrarDetalle();
