import { api, button, el, emptyRow, feedback, row, submissionId } from "./comun.js";

let cliente = null;
let elegida = null;
let detalle = [];
let dias = 0;
let solicitud = submissionId();
let guardando = false;
let fechasVersion = 0;
const tasa = Number(el("reservation").dataset.igv);
const money = new Intl.NumberFormat("es-PE", { style: "currency", currency: "PEN" });
const soles = cents => money.format(cents / 100);
const importe = line => Math.round(line.tarifa * 100) * dias;

function mostrarDetalle() {
    const lines = detalle.map(line => row([line.numero, line.tipo, line.huesped, money.format(line.tarifa),
        dias, soles(importe(line)), button("Eliminar", () => {
            detalle = detalle.filter(item => item.id !== line.id);
            solicitud = submissionId();
            mostrarDetalle();
        })]));
    el("reserva-detalle").replaceChildren(...(lines.length ? lines : [emptyRow(7, "Aún no has agregado habitaciones.")]));
    const subtotal = detalle.reduce((sum, line) => sum + importe(line), 0);
    const igv = Math.round(subtotal * tasa + 1e-9);
    el("subtotal").textContent = soles(subtotal);
    el("igv").textContent = soles(igv);
    el("total").textContent = soles(subtotal + igv);
    el("grabar-reserva").disabled = guardando || !cliente || !dias || detalle.length === 0;
}

function seleccionarCliente(value) {
    cliente = value;
    el("cliente-elegido").textContent = value ?
        value.id + " · " + value.nombres + " " + value.apellidos : "Sin cliente seleccionado";
    el("cliente-elegido").classList.toggle("muted", !value);
    el("clientes-encontrados").hidden = true;
    solicitud = submissionId();
    mostrarDetalle();
}

el("buscar-cliente").addEventListener("submit", async event => {
    event.preventDefault();
    const submit = event.submitter;
    submit.disabled = true;
    seleccionarCliente(null);
    feedback("");
    try {
        const query = encodeURIComponent(el("cliente-q").value.trim());
        const results = await api("/api/reservas/clientes?q=" + query);
        if (results.length === 0) {
            feedback("Cliente no existe. Puedes registrarlo en Agregar cliente.");
            el("nuevo-cliente").open = true;
            el("nombres").focus();
            return;
        }
        if (results.length === 1) {
            seleccionarCliente(results[0]);
            return;
        }
        const list = el("clientes-encontrados");
        list.replaceChildren(...results.map(item => button(
            item.id + " · " + item.nombres + " " + item.apellidos, () => seleccionarCliente(item))));
        list.hidden = false;
    } catch (error) { feedback(error.message); }
    finally { submit.disabled = false; }
});

el("registrar-cliente").addEventListener("submit", async event => {
    event.preventDefault();
    event.submitter.disabled = true;
    try {
        seleccionarCliente(await api("/api/reservas/clientes", {
            nombres: el("nombres").value, apellidos: el("apellidos").value
        }));
        el("nuevo-cliente").open = false;
        event.target.reset();
        feedback("Cliente registrado y seleccionado.", "success");
    } catch (error) { feedback(error.message); }
    finally { event.submitter.disabled = false; }
});

function actualizarFechas() {
    fechasVersion++;
    const hadRooms = detalle.length > 0;
    const start = el("llegada").valueAsNumber;
    const end = el("salida").valueAsNumber;
    const difference = (end - start) / 86400000;
    dias = Number.isInteger(difference) && difference >= 1 && difference <= 365 ? difference : 0;
    el("dias").textContent = dias || "—";
    detalle = [];
    elegida = null;
    el("room-results").hidden = true;
    el("room-hint").hidden = false;
    el("agregar-habitacion").hidden = true;
    solicitud = submissionId();
    if (hadRooms) feedback("Las fechas cambiaron. Vuelve a consultar y agregar las habitaciones.", "info");
    mostrarDetalle();
}
el("llegada").addEventListener("change", actualizarFechas);
el("salida").addEventListener("change", actualizarFechas);

el("buscar-habitacion").addEventListener("click", async event => {
    if (!dias) {
        feedback("Ingresa una salida posterior a la llegada. La estadía máxima es de 365 noches.");
        el("llegada").focus();
        return;
    }
    const current = fechasVersion;
    const trigger = event.currentTarget;
    trigger.disabled = true;
    feedback("");
    try {
        const params = new URLSearchParams({ llegada: el("llegada").value, salida: el("salida").value });
        const rooms = await api("/api/reservas/habitaciones?" + params);
        if (current !== fechasVersion) return;
        el("room-list").replaceChildren(...rooms.map(room => {
            const state = document.createElement("span");
            state.className = "room-state " + room.estado.toLowerCase();
            state.textContent = room.estado;
            return row([room.numero, room.tipo, money.format(room.tarifa), state,
                room.estado === "Disponible" ? button("Seleccionar", () => {
                    elegida = room;
                    el("habitacion-elegida").textContent = "Habitación " + room.numero + " · " + room.tipo;
                    el("agregar-habitacion").hidden = false;
                    el("huesped").focus();
                }) : "—"]);
        }));
        el("room-results").hidden = false;
        el("room-hint").hidden = true;
        if (!rooms.some(room => room.estado === "Disponible")) {
            feedback("No hay habitaciones disponibles. Selecciona Salir para volver al menú.", "error", true);
            el("reserva-borrador").inert = true;
            el("grabar-reserva").disabled = true;
        }
    } catch (error) { if (current === fechasVersion) feedback(error.message); }
    finally { trigger.disabled = false; }
});

el("agregar-habitacion").addEventListener("submit", event => {
    event.preventDefault();
    const huesped = el("huesped").value.trim();
    if (!elegida || !dias || !huesped) {
        feedback("Selecciona una habitación e ingresa el nombre del huésped.");
        return;
    }
    if (detalle.some(item => item.id === elegida.id)) {
        feedback("La habitación ya está en el detalle.");
        return;
    }
    detalle.push({ ...elegida, huesped });
    solicitud = submissionId();
    elegida = null;
    event.target.reset();
    event.target.hidden = true;
    feedback("");
    mostrarDetalle();
});

el("grabar-reserva").addEventListener("click", async () => {
    const draft = el("reserva-borrador");
    guardando = true;
    draft.inert = true;
    mostrarDetalle();
    feedback("");
    try {
        const saved = await api("/api/reservas", { solicitud, clienteId: cliente.id,
            llegada: el("llegada").value, salida: el("salida").value,
            habitaciones: detalle.map(line => ({ habitacionId: line.id, huesped: line.huesped })) });
        feedback("Reserva generada con el Nro. " + saved.numero + ".", "success", true);
        el("grabar-reserva").hidden = true;
        el("subtotal").textContent = money.format(saved.subtotal);
        el("igv").textContent = money.format(saved.igv);
        el("total").textContent = money.format(saved.total);
    } catch (error) {
        guardando = false;
        draft.inert = false;
        mostrarDetalle();
        feedback(error.message, "error", true);
    }
});

mostrarDetalle();
