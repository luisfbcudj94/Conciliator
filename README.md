# Conciliator — Data Reconciliation SaaS Platform

**Reconcile millions of records in minutes.** Conciliator is a modern, self-service data reconciliation platform that compares two data sources (CSV/XLSX files), identifies matches, partial matches, and unmatched records with configurable rules and intelligent matching.

> Built for finance teams, accountants, e-commerce operators, and anyone who needs to verify that two datasets agree.

---

## 🚀 Quick Start

```powershell
.\start-no-docker.ps1
```

Opens at `http://localhost:4200` — no Docker needed.

---

## ✨ Features

### Core Reconciliation
- **File Upload** — CSV and XLSX up to 150 MB, auto column detection and type inference
- **4 Match Strategies** — Exact, Fuzzy (Levenshtein), Numeric (tolerance), Pattern (regex)
- **6 Transformations** — Trim, UpperCase, LowerCase, Replace, Remove, Regex — applied before matching
- **Case-Insensitive** — Toggle per rule
- **500K+ Rows** — Parallel chunk processing (10K/chunk)
- **Real-Time Progress** — Live polling while jobs process
- **3 Result Types** — Exact Match, Partial Match, Unmatched — with field-level detail

### 📊 Analytics Dashboard
- KPI cards: jobs, match rate, rows processed, unmatched count
- Monthly trend chart with direction indicator (improving/declining/stable)
- Recent jobs quick-access list

### 📋 6 Rule Templates
1. Commission Reconciliation (CJ/Rakuten/ShareASale)
2. Bank Reconciliation
3. AP/AR Reconciliation
4. Inventory Count
5. Payment Gateway (Stripe/PayPal)
6. Insurance Claims

### 📚 Playbooks
Saved combinations of rules + mappings. Apply to new files with one click.

### 🔑 API Keys
SHA-256 hashed keys with permissions (Read/Write/Export), rate limits, expiration. Raw key shown once at creation.

### 🔍 Audit Trail
19 action types tracked. Filter by action, date, resource. 1-year retention.

### 📤 Export
CSV download filtered by status (All/Exact/Partial/Unmatched).

### ⏰ Scheduled Jobs
Cron-based recurring reconciliations with last-run tracking.

### 🔔 Notifications
- **Email** (SendGrid) — completion summaries, failure alerts, threshold warnings
- **Slack** — rich Block Kit messages
- **Microsoft Teams** — Adaptive Cards
- **Webhooks** — HMAC-signed HTTP POST on job events
- **Threshold Alerts** — match rate below configured %

### 🛡️ PII Data Masking
Auto-detect emails, SSNs, credit cards, phones, names. 30+ sensitive fields. GDPR/HIPAA/SOC2 ready.

### 🤖 Intelligence
- **AI Column Mapping** — 4-pass heuristic suggestions with confidence scores
- **Anomaly Detection** — statistical outliers (3σ)
- **Data Quality Analysis** — null rates, uniqueness, type consistency

### 💳 Billing (Stripe)
| Tier | Price | Rows/mo | File Size | Jobs | Users |
|------|-------|---------|-----------|------|-------|
| Starter | $49/mo | 100K | 50 MB | 1 | 1 |
| Pro | $199/mo | 1M | 250 MB | 3 | 5 |
| Business | $799/mo | 10M | 1 GB | 10 | 25 |
| Enterprise | Custom | Unlimited | 5 GB | Unlimited | Unlimited |

### 👥 Multi-Tenancy & Auth
JWT auth (Auth0 ready), full tenant isolation, RBAC (Owner/Admin/Editor/Viewer), dev mode bypass, 14-day free trial.

### ⚙️ Integrations Page
Configure Slack/Teams webhooks, test connections, PII masking toggle.

---

## 📡 50 API Endpoints

**Files:** upload source, upload target
**Rules:** CRUD (4)
**Templates:** list, apply (2)
**Reconciliation:** start, jobs, status, matches, process, export, cancel, retry (8)
**Intelligence:** suggest-mappings, analyze, data-quality (3)
**Analytics:** dashboard, trends (2)
**Tenant:** provision, me, users, usage (4)
**Playbooks:** CRUD (4)
**API Keys:** list, create, revoke (3)
**Audit:** search (1)
**Integrations:** chat GET/PUT, chat test, masking GET/PUT (5)
**Webhooks:** CRUD (3)
**Notifications:** preferences GET/PUT (2)
**Scheduled Jobs:** CRUD (4)
**Billing:** checkout, portal, webhook (3)

---

## 🏗️ Tech Stack

| Layer | Technology |
|-------|-----------|
| Frontend | Angular 19, TypeScript 5, Bootstrap 5, Signals, OnPush |
| Backend | .NET 8, Azure Functions (isolated), C# 13 |
| Database | Azure Cosmos DB (11 containers) |
| Storage | Azure Blob Storage |
| Auth | Auth0 (JWT) |
| Billing | Stripe |
| Email | SendGrid |
| Architecture | Clean Architecture, CQRS (MediatR), DDD |

---

## 🖥️ Local Development

**Prerequisites:** Node.js 18+, .NET 8 SDK, Azure Functions Core Tools v4, Cosmos DB Emulator

```powershell
.\start-no-docker.ps1    # Starts everything automatically
```

| Service | Port | Tool |
|---------|------|------|
| Angular | 4200 | ng serve |
| Azure Functions | 7071 | func start |
| Cosmos DB | 8081 | Windows Emulator |
| Azurite | 10000 | npm azurite |

---

## 📊 By the Numbers

| Metric | Count |
|--------|-------|
| API Endpoints | 50 |
| Cosmos DB Containers | 11 |
| Feature Modules | 12 |
| Sidebar Nav Items | 10 |
| Rule Templates | 6 |
| Match Strategies | 4 |
| Transformations | 6 |
| Audit Actions | 19 |
| Domain Entities | 12 |
| Pricing Tiers | 4 |

---

## 📄 License

Proprietary. All rights reserved.
# Conciliator

**Plataforma web de conciliación de datos** — Compara y verifica dos fuentes de datos (CSV/XLSX) de manera eficiente, identificando coincidencias, coincidencias parciales y discrepancias.

---

## ¿Qué es Conciliator?

Conciliator es una herramienta online que te permite subir dos archivos de datos (fuente y destino), definir reglas de comparación personalizadas y ejecutar una conciliación automática. El sistema clasifica cada registro como:

- **Match (Coincidencia exacta)** — Los campos comparados son idénticos según las reglas configuradas.
- **Partial Match (Coincidencia parcial)** — Los campos son similares pero no idénticos (ej. diferencias menores de ortografía o tolerancia numérica).
- **Unmatched (Sin coincidencia)** — No se encontró un registro correspondiente en el archivo destino.

Está diseñado para manejar **archivos grandes (500,000+ filas)** procesándolos en paralelo por chunks.

---

## Funcionalidades principales

### 1. Carga de archivos
- Soporta **CSV** y **XLSX** (Excel).
- Drag & drop o selección manual de archivos.
- **Preview instantáneo** de los datos en el navegador antes de subirlos al servidor.
- **Detección automática de tipos** de columnas (texto, número, fecha, booleano).
- Validación de formato y estructura del archivo.

### 2. Mapeo de columnas
- Define qué columna del archivo fuente corresponde a qué columna del archivo destino.
- Puedes agregar múltiples mapeos para comparar varios campos a la vez.
- Interfaz visual con selectores de columnas.

### 3. Reglas de conciliación
- **Match Exacto** — Comparación directa valor a valor.
- **Match Fuzzy** — Comparación por similitud (distancia de Levenshtein). Útil para nombres con errores de escritura. Configura el umbral de similitud.
- **Match Numérico** — Comparación con tolerancia configurable (ej. ±0.01 para centavos).
- **Match por Patrón** — Comparación usando expresiones regulares.

### 4. Transformaciones
Antes de comparar, puedes aplicar transformaciones a los valores:
- **Trim** — Elimina espacios en blanco al inicio y final.
- **UpperCase / LowerCase** — Convierte a mayúsculas o minúsculas.
- **Replace** — Reemplaza un texto por otro.
- **Remove** — Elimina caracteres específicos.
- **Regex** — Aplica una expresión regular de reemplazo.

### 5. Exclusiones
- Define valores o patrones que deben ser **excluidos** de la conciliación.
- Ejemplo: excluir registros con status "CANCELADO" o valores nulos.

### 6. Procesamiento en paralelo
- Los archivos grandes se dividen en **chunks de 10,000 filas**.
- Cada chunk se procesa en paralelo usando Azure Durable Functions.
- Puedes ver el **progreso en tiempo real** (barra de progreso con porcentaje).

### 7. Visualización de resultados
- **Tarjetas de resumen**: total de registros, matches, parciales, sin coincidencia, tasa de match.
- **Tabla de resultados** con filtros por estado (Match / Partial / Unmatched).
- Cada fila muestra los campos comparados lado a lado con indicador de coincidencia.
- **Paginación** para navegar grandes volúmenes de resultados.
- Códigos de color: verde (match), amarillo (parcial), rojo (sin coincidencia).

### 8. Dashboard
- Vista general con todos los jobs de conciliación recientes.
- Estado de cada job (En cola, Procesando, Completado, Fallido).
- Acceso rápido para ver resultados de cualquier job.

---

## Guía de uso paso a paso

### Paso 1: Iniciar la aplicación

1. Asegúrate de tener Docker Desktop corriendo.
2. Abre una terminal y ejecuta:
   ```bash
   docker-compose up -d
   ```
   Esto levanta la base de datos (Cosmos DB emulator) y el almacenamiento local (Azurite).

3. Inicia el backend:
   ```bash
   cd backend/src/Conciliator.Functions
   func start
   ```

4. Inicia el frontend:
   ```bash
   cd frontend
   ng serve
   ```

5. Abre tu navegador en **http://localhost:4200**

---

### Paso 2: Configurar reglas (opcional pero recomendado)

1. En el menú lateral, haz clic en **Rules**.
2. Haz clic en **New Rule**.
3. Completa el formulario:
   - **Rule Name**: Un nombre descriptivo (ej. "Comparar ID de cliente").
   - **Source Field**: El nombre de la columna en tu archivo fuente (ej. "customer_id").
   - **Target Field**: El nombre de la columna en tu archivo destino (ej. "id_cliente").
   - **Match Type**: Selecciona el tipo de comparación.
   - **Tolerance**: Solo para Numeric y Fuzzy — define el margen de tolerancia.
   - **Transformations**: Selecciona las transformaciones que quieras aplicar antes de comparar.
4. Haz clic en **Create**.
5. Puedes crear múltiples reglas con diferentes prioridades. Las reglas con mayor prioridad se evalúan primero.

---

### Paso 3: Subir archivos

1. En el menú lateral, haz clic en **Upload Files**.
2. El asistente tiene 4 pasos:

   **Paso 2.1 — Seleccionar archivos**
   - Arrastra tu **archivo fuente** (Source) al área de la izquierda.
   - Arrastra tu **archivo destino** (Target) al área de la derecha.
   - Ambos pueden ser CSV o XLSX.

   **Paso 2.2 — Preview de datos**
   - Verás las primeras filas de cada archivo.
   - Verifica que las columnas y tipos de datos se detectaron correctamente.
   - Los tipos detectados aparecen debajo de cada encabezado (string, number, date, boolean).

   **Paso 2.3 — Mapeo de columnas**
   - Define qué columna del fuente corresponde a qué columna del destino.
   - Haz clic en **Add Mapping** para agregar más pares.
   - Ejemplo: `customer_id` (fuente) → `id_cliente` (destino).

   **Paso 2.4 — Confirmar y subir**
   - Revisa el resumen: nombre de archivos, número de filas, mapeos configurados.
   - Haz clic en **Upload & Start** para iniciar la conciliación.

---

### Paso 4: Monitorear el progreso

- Después de subir, serás redirigido automáticamente a la pantalla de resultados.
- Verás una **barra de progreso** que se actualiza cada 2 segundos.
- Estados posibles:
  - **Queued** — En espera de procesamiento.
  - **Processing** — Se están procesando los chunks (ej. "15/50 chunks").
  - **Completed** — La conciliación terminó exitosamente.
  - **Failed** — Ocurrió un error (se muestra el mensaje de error).

---

### Paso 5: Revisar resultados

Una vez completado:

1. **Tarjetas de resumen** muestran las estadísticas generales:
   - Total de registros procesados.
   - Número de matches exactos, parciales y sin coincidencia.
   - Tasa de match (porcentaje).

2. **Filtrar resultados** usando las pestañas:
   - **All** — Todos los registros.
   - **Matched** — Solo coincidencias exactas (verde).
   - **Partial** — Solo coincidencias parciales (amarillo).
   - **Unmatched** — Solo registros sin coincidencia (rojo).

3. **Cada fila** muestra:
   - El estado del match.
   - El puntaje de confianza (0-100%).
   - Un resumen de los campos del registro fuente y destino.
   - Los campos que coincidieron y los que no (badges verdes/rojos).

4. Usa los **botones de paginación** en la parte inferior para navegar.

---

### Paso 6: Dashboard

- Regresa al **Dashboard** para ver un historial de todos tus jobs.
- Cada job muestra: archivos, estado, conteo de matches/unmatches, progreso, fecha.
- Haz clic en **View** para abrir los resultados de cualquier job anterior.

---

## Formatos de archivo soportados

| Formato | Extensión | Notas |
|---------|-----------|-------|
| CSV | `.csv` | Delimitado por comas, con encabezados en la primera fila |
| Excel | `.xlsx`, `.xls` | Se lee la primera hoja del libro |

**Recomendaciones:**
- Asegúrate de que la **primera fila contenga los encabezados** de las columnas.
- Evita celdas combinadas en archivos Excel.
- Para archivos muy grandes (>100MB), prefiere CSV sobre XLSX por mejor rendimiento.
- Los valores vacíos se tratan como nulos en la comparación.

---

## Ejemplos de uso común

### Conciliar extractos bancarios
1. **Fuente**: Extracto del banco (CSV).
2. **Destino**: Registros contables internos (XLSX).
3. **Regla 1**: Comparar `monto` con tolerancia numérica de ±0.01.
4. **Regla 2**: Comparar `referencia` con match exacto + transformación Trim + UpperCase.
5. Resultado: Identificar transacciones que no coinciden entre el banco y la contabilidad.

### Verificar migración de datos
1. **Fuente**: Base de datos origen (exportada a CSV).
2. **Destino**: Base de datos destino (exportada a CSV).
3. **Regla**: Comparar `id` exacto + comparar `nombre` con match fuzzy (tolerancia 0.90).
4. Resultado: Verificar que todos los registros se migraron correctamente.

### Comparar inventarios
1. **Fuente**: Inventario del sistema A.
2. **Destino**: Inventario del sistema B.
3. **Regla 1**: Comparar `sku` exacto.
4. **Regla 2**: Comparar `cantidad` con tolerancia 0.
5. **Exclusión**: Excluir productos con status "DESCONTINUADO".

---

## Requisitos del sistema

- **Docker Desktop** (para Cosmos DB Emulator y Azurite)
- **Node.js 18+** y **Angular CLI 19**
- **.NET 8 SDK** y **Azure Functions Core Tools v4**
- Navegador moderno (Chrome, Edge, Firefox)

---

## Arquitectura técnica (resumen)

| Componente | Tecnología |
|------------|-----------|
| Frontend | Angular 19, Bootstrap 5, SheetJS, AG Grid |
| Backend | .NET 8, Azure Functions (Isolated Worker) |
| Procesamiento | Durable Functions (Fan-out/Fan-in), Azure Queue Storage |
| Base de datos | Cosmos DB (emulador local) |
| Almacenamiento | Azure Blob Storage (Azurite local) |
| Patrones | CQRS (MediatR), Strategy Pattern, Vertical Slice |