CREATE TABLE IF NOT EXISTS clientes (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    nombres varchar(80) NOT NULL,
    apellidos varchar(80) NOT NULL
);

CREATE TABLE IF NOT EXISTS habitaciones (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    numero varchar(12) NOT NULL UNIQUE,
    tipo varchar(35) NOT NULL,
    tarifa numeric(10,2) NOT NULL CHECK (tarifa >= 0),
    estado varchar(12) NOT NULL CHECK (estado IN ('Disponible', 'Reservado', 'Ocupado'))
);

CREATE TABLE IF NOT EXISTS reservas (
    numero integer GENERATED ALWAYS AS IDENTITY (START WITH 666) PRIMARY KEY,
    solicitud uuid NOT NULL UNIQUE,
    cliente_id integer NOT NULL REFERENCES clientes(id),
    llegada date NOT NULL,
    salida date NOT NULL CHECK (salida > llegada),
    subtotal numeric(16,2) NOT NULL CHECK (subtotal >= 0),
    total numeric(16,2) NOT NULL CHECK (total >= subtotal),
    creada timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS reserva_detalles (
    reserva_numero integer NOT NULL REFERENCES reservas(numero),
    habitacion_id integer NOT NULL REFERENCES habitaciones(id),
    huesped varchar(120) NOT NULL,
    tarifa numeric(10,2) NOT NULL CHECK (tarifa >= 0),
    estado varchar(12) NOT NULL DEFAULT 'Reservado' CHECK (estado IN ('Reservado', 'Ocupado')),
    PRIMARY KEY (reserva_numero, habitacion_id)
);

CREATE INDEX IF NOT EXISTS ix_reserva_detalles_habitacion
    ON reserva_detalles (habitacion_id);

CREATE TABLE IF NOT EXISTS operarios (
    codigo varchar(12) PRIMARY KEY,
    nombre varchar(80) NOT NULL
);

CREATE TABLE IF NOT EXISTS materiales (
    id integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    codigo varchar(12) NOT NULL UNIQUE,
    nombre varchar(80) NOT NULL,
    marca varchar(60) NOT NULL
);

CREATE TABLE IF NOT EXISTS requerimientos (
    numero integer GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    solicitud uuid NOT NULL UNIQUE,
    operario_codigo varchar(12) NOT NULL REFERENCES operarios(codigo),
    creado timestamptz NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE TABLE IF NOT EXISTS requerimiento_detalles (
    requerimiento_numero integer NOT NULL REFERENCES requerimientos(numero),
    material_id integer NOT NULL REFERENCES materiales(id),
    cantidad integer NOT NULL CHECK (cantidad > 0),
    PRIMARY KEY (requerimiento_numero, material_id)
);

CREATE TABLE IF NOT EXISTS versiones_demo (
    numero integer PRIMARY KEY
);

DO $$
BEGIN
    INSERT INTO versiones_demo (numero) VALUES (1) ON CONFLICT DO NOTHING;
    IF FOUND THEN
        INSERT INTO clientes (nombres, apellidos) VALUES
            ('Lucía', 'Vargas Rojas'), ('Diego', 'Torres Salas'), ('Valeria', 'Mendoza Ruiz');
        INSERT INTO habitaciones (numero, tipo, tarifa, estado) VALUES
            ('101', 'Individual', 95.00, 'Disponible'), ('102', 'Doble', 145.00, 'Disponible'),
            ('201', 'Matrimonial', 165.00, 'Disponible'), ('202', 'Doble', 145.00, 'Disponible'),
            ('203', 'Suite', 230.00, 'Ocupado'), ('301', 'Suite', 250.00, 'Reservado');
        INSERT INTO operarios (codigo, nombre) VALUES ('OP001', 'Operario de taller');
        INSERT INTO materiales (codigo, nombre, marca) VALUES
            ('MAT-001', 'Tablero de melamina 18 mm', 'Pelíkano'),
            ('MAT-002', 'Bisagra de cazoleta 35 mm', 'Häfele'),
            ('MAT-003', 'Tornillo para madera 4 × 40 mm', 'Fixser'),
            ('MAT-004', 'Canto PVC blanco 22 mm', 'Rehau'),
            ('MAT-005', 'Corredera telescópica 45 cm', 'Hettich');
    END IF;
END;
$$;
