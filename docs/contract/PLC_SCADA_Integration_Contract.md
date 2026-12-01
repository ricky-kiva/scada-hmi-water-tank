# PLC–SCADA Integration Contract

**System:** Simple Tank Level Monitoring & Control System  
**Version:** 1.0  
**Protocol:** Modbus TCP  
**PLC:** CODESYS V3.5 (`CODESYS Control Win V3`)  
**SCADA:** WPF / C# (.NET 10)  

> Single source of truth for Modbus TCP communication between the PLC and SCADA repositories. Both sides must implement this contract without relying on internal implementation details of the other repository.

---

## 1. Connection & Memory Model

| Parameter | Specification |
|---|---|
| **Protocol** | Modbus TCP |
| **PLC Role** | Server (Slave), continuous listener |
| **SCADA Role** | Client (Master) |
| **Default Endpoint** | `127.0.0.1:502` (configurable on SCADA), Unit ID `1` |
| **Timeout** | `2000 ms` (recommended for TCP connect and per-request response) |
| **Memory Areas** | Coils (`0x`), Discrete Inputs (`1x`), Input Registers (`3x`), and Holding Registers (`4x`) are strictly separate; bit tables must **not** overlay register words |

---

## 2. Data Encoding & Write Rules

- **`BOOL`:** `1` = `TRUE`, `0` = `FALSE`.
- **`UINT16`:** 1 register (16-bit unsigned integer, big-endian).
- **`FLOAT32` (IEEE 754 single-precision):** 2 consecutive registers in **Big-Endian, Most Significant Word First (`ABCD`)** order:
  - `Register[N]` = high word (`bits 31..16`, bytes `AB`)
  - `Register[N+1]` = low word (`bits 15..0`, bytes `CD`)
  - **Scaling:** `1.0` (values are sent directly in engineering units `%` or `%/s`).
  - **Example (`80.0`):** IEEE 754 `0x42A00000` → `Register[N] = 0x42A0`, `Register[N+1] = 0x0000`.
- **Atomic `FLOAT32` Writes (Required):** SCADA **MUST** write every `FLOAT32` signal (`FillCommand`, `DrainCommand`, `AlarmThreshold`) using **Function Code `16` (Write Multiple Registers, `count = 2`)**. Never split a `FLOAT32` write into two FC `06` requests.

---

## 3. Modbus Register Map

> **Addressing:** `Addr` is the **0-based** protocol address. `Modicon` is the **1-based** reference.

### 3.1 PLC → SCADA (Read-Only)

#### Discrete Inputs (`1x`, FC `02`)

| Addr | Modicon | Signal | Type | `1` (Active) | `0` (Inactive) | Definition |
|---|---|---|---|---|---|---|
| `0` | `10001` | `TankFault` | `BOOL` | Fault | Normal | `TRUE` when a seized-valve fault is active on the tank. |
| `1` | `10002` | `HighLevelAlarm` | `BOOL` | Alarm | Normal | `TRUE` when `TankLevel >= AlarmThreshold`. |
| `2` | `10003` | `AlarmActive` | `BOOL` | Alarm | Normal | `TankFault OR HighLevelAlarm` (matches simulation beacon). |
| `3` | `10004` | `SimCommsOk` | `BOOL` | Healthy | Down | `TRUE` when PLC ↔ simulation link is healthy; `FALSE` on link failure. |

#### Input Registers (`3x`, FC `04`)

| Addr | Regs | Modicon | Signal | Type | Range / Units | Definition |
|---|---|---|---|---|---|---|
| `0` | 2 | `30001–30002` | `TankLevel` | `FLOAT32` (`ABCD`) | `0.0–100.0 %` | Current tank level from simulation. |
| `2` | 2 | `30003–30004` | `TankLevelRateOfChange` | `FLOAT32` (`ABCD`) | Signed `%/s` | `dLevel/dt` calculated by PLC (`> 0` rising, `< 0` falling, `0.0` steady). |
| `4` | 2 | `30005–30006` | `ActualFillOutput` | `FLOAT32` (`ABCD`) | `0.0–100.0 %` | Fill command output to tank (`0.0` when `MachineState <> RUNNING`). |
| `6` | 2 | `30007–30008` | `ActualDrainOutput` | `FLOAT32` (`ABCD`) | `0.0–100.0 %` | Drain command output to tank (`0.0` when `MachineState <> RUNNING`). |
| `8` | 1 | `30009` | `MachineState` | `UINT16` | `0`, `1`, `2` | `0 = STOPPED`, `1 = RUNNING`, `2 = FAULT` (Section 5). |
| `9` | 1 | `30010` | `AlarmCode` | `UINT16` | `0–3` | Bitmask: bit 0 = `HighLevelAlarm`, bit 1 = `TankFault` (Section 6). |
| `10` | 1 | `30011` | `PlcHeartbeat` | `UINT16` | `0–65535` | Wrapping counter incremented by PLC every `500 ms`. |

### 3.2 SCADA → PLC (Read/Write)

#### Coils (`0x`, FC `01` / `05` / `15`)

| Addr | Modicon | Signal | Type | Boot Default | Definition |
|---|---|---|---|---|---|
| `0` | `00001` | `MachineCommand` | `BOOL` | `FALSE` (`0`) | `TRUE` = Start request (rising edge required), `FALSE` = Stop request. |

#### Holding Registers (`4x`, FC `03` / `16`)

| Addr | Regs | Modicon | Signal | Type | Range / Units | Startup Value | Definition |
|---|---|---|---|---|---|---|---|
| `0` | 2 | `40001–40002` | `FillCommand` | `FLOAT32` (`ABCD`) | `0.0–100.0 %` | `0.0` | Desired fill valve opening. Fill OFF must write `0.0` immediately. |
| `2` | 2 | `40003–40004` | `DrainCommand` | `FLOAT32` (`ABCD`) | `0.0–100.0 %` | `0.0` | Desired drain valve opening. Drain OFF must write `0.0` immediately. |
| `4` | 2 | `40005–40006` | `AlarmThreshold` | `FLOAT32` (`ABCD`) | `0.0–100.0 %` | `80.0` (effective) | High-level alarm threshold (`TankLevel >= AlarmThreshold`). See Section 7.1 for boot behavior. |

---

## 4. Cycle Timing & Polling

- **PLC Scan Cycle:** `20–50 ms` cyclic execution (inputs, state machine, rate of change, alarms, outputs).
- **SCADA Poll Interval:** `200–500 ms` (`250 ms` recommended).
- **SCADA Batch Reads (per poll):**
  - FC `02`: `addr = 0, count = 4`
  - FC `04`: `addr = 0, count = 11`
  - FC `01`: `addr = 0, count = 1`
  - FC `03`: `addr = 0, count = 6` (on startup/reconnect)
- **SCADA Write Timing:**
  - Button actions (`Start/Stop`, `Fill OFF`, `Drain OFF`): write immediately.
  - Continuous slider drags (`FillCommand`, `DrainCommand`, `AlarmThreshold`): throttle/debounce (`100–150 ms`) and send the final value on release.
- **Non-Blocking Poll Loop:** Do not block the Modbus poll loop on database writes (e.g., SCADA's `10 s` snapshot logging of `TankLevel`, `FillCommand`, `DrainCommand`, `TankFault`, `AlarmActive`).

---

## 5. State Machine (`MachineState`)

| Value | Name | Valve Outputs (`ActualFillOutput`, `ActualDrainOutput`) |
|---|---|---|
| `0` | `STOPPED` | Forced to `0.0%` |
| `1` | `RUNNING` | Follow clamped `FillCommand` and `DrainCommand` (`0.0–100.0%`) |
| `2` | `FAULT` | Forced to `0.0%` immediately |

```text
           TankFault = TRUE
   ┌───────────────────────────────┐
   │                               ▼
STOPPED ──(Start Rising Edge)──► RUNNING ──(TankFault = TRUE)──► FAULT
   ▲                               │                               │
   │       MachineCommand = FALSE  │                               │
   └───────────────────────────────┘                               │
   ▲                                                               │
   └──────────────────(TankFault = FALSE: auto-clear)──────────────┘
```

### Transition & Synchronization Rules

1. **`STOPPED → RUNNING`:** Requires a rising edge (`FALSE → TRUE`) on `MachineCommand` while `TankFault = FALSE`. Holding `MachineCommand = TRUE` across a fault does **not** restart the machine.
2. **`RUNNING → STOPPED`:** Immediate when `MachineCommand = FALSE`. Outputs drop to `0.0%`; `FillCommand` and `DrainCommand` registers keep their setpoints unless SCADA writes `0.0`.
3. **`STOPPED` or `RUNNING → FAULT`:** Immediate when `TankFault = TRUE`. Outputs drop to `0.0%`.
   - *Simulation constraint:* A seized valve holds its last physical opening even when the PLC commands `0.0%`, so `TankLevel` may keep changing during `FAULT`. SCADA must display live `TankLevel`.
4. **`FAULT → STOPPED` (Auto-Clear):** When `TankFault` becomes `FALSE`, the PLC transitions to `STOPPED` (never directly to `RUNNING`).
   - *SCADA UI sync:* When SCADA observes `MachineState = 2 (FAULT)` or `FAULT → STOPPED`, it must reset its Start/Stop state to Stopped and write `MachineCommand = FALSE` if its local toggle was `TRUE`, requiring a fresh `FALSE → TRUE` edge to restart.

---

## 6. Alarms & Faults

| Condition | `HighLevelAlarm` (`1x1`) | `TankFault` (`1x0`) | `AlarmActive` (`1x2`) | `AlarmCode` (`3x9`) | Simulation Beacon / Horn |
|---|---|---|---|---|---|
| `TankLevel < AlarmThreshold` AND `NOT TankFault` | `0` | `0` | `0` | `0` (`0b00`) | Beacon OFF, Horn OFF |
| `TankLevel >= AlarmThreshold` AND `NOT TankFault` | `1` | `0` | `1` | `1` (`0b01`) | Beacon ON, Horn OFF |
| `TankLevel < AlarmThreshold` AND `TankFault` | `0` | `1` | `1` | `2` (`0b10`) | Beacon ON, Horn ON |
| `TankLevel >= AlarmThreshold` AND `TankFault` | `1` | `1` | `1` | `3` (`0b11`) | Beacon ON, Horn ON |

- **Continuous Evaluation:** PLC evaluates `HighLevelAlarm` in all `MachineState` values. `HighLevelAlarm` only annunciates; it does **not** trip `FAULT`, so the operator can remain in `RUNNING` and drain the tank.
- **Single Source of Truth:** SCADA must read `AlarmActive`, `HighLevelAlarm`, `TankFault`, and `AlarmCode` from the PLC and must **not** independently evaluate `TankLevel >= AlarmThreshold` for alarm status.

---

## 7. Startup, Validation & Communication Recovery

### 7.1 PLC Boot Defaults

- `MachineState`: `0` (`STOPPED`), or `2` (`FAULT`) if `TankFault = TRUE` at boot.
- `MachineCommand`: `FALSE` (`0`).
- `FillCommand`, `DrainCommand`: `0.0%`.
- `AlarmThreshold`: Holding Register `40005–40006` starts at `0.0` in raw PLC Modbus memory until the first write. The PLC defaults internally to `80.0%` until SCADA writes the initial threshold; once synced, explicit `0.0%` writes are honored.

### 7.2 Command Validation & Clamping

- **Out-of-range (`< 0.0` or `> 100.0`):** PLC clamps `FillCommand`, `DrainCommand`, and `AlarmThreshold` to `[0.0, 100.0]`. SCADA UI must also enforce `0–100`.
- **`NaN` / `±Infinity`:** PLC rejects and resets `FillCommand` / `DrainCommand` to `0.0%`, and `AlarmThreshold` to the last valid value (or `80.0%`). SCADA must never transmit `NaN` or `Infinity`.
- **Start during `FAULT`:** `MachineCommand = TRUE` is ignored while `MachineState = 2 (FAULT)`.

### 7.3 Disconnect Behavior

- **SCADA Detection:** Declare communication failure on any read/write error, timeout `> 2000 ms`, or `PlcHeartbeat` unchanged for `> 3000 ms` (`6` missed `500 ms` ticks). Mark connection **Disconnected**, show non-blocking error feedback, and stop logging stale values as live reads.
- **PLC Autonomous Operation:** PLC continues running without SCADA—`TankFault` trips `FAULT` and zeroes outputs, alarms and beacon continue updating, and the last `MachineState` (`STOPPED`/`RUNNING`) and last valid `FillCommand`, `DrainCommand`, and `AlarmThreshold` are retained.

### 7.4 Connect / Reconnect Sequence

When SCADA connects or reconnects to the PLC:

1. **Read State First:** Read Discrete Inputs (`0..3`), Input Registers (`0..10`), Coil (`0`), and Holding Registers (`0..5`) before sending any commands.
2. **Sync `AlarmThreshold`:**
   - If Holding Registers `4..5` read `0.0` on initial startup (no prior write since PLC boot), SCADA writes `80.0` (or its persisted threshold) via FC `16`.
   - If Holding Registers `4..5` are non-zero (reconnecting to an already-running PLC), SCADA adopts the PLC's active value.
3. **Sync UI:**
   - Set Start/Stop state from `MachineState` (`1` → Running; `0` or `2` → Stopped). If `MachineState <> 1` while `Coil 0` is `TRUE`, write `Coil 0 = FALSE`.
   - Sync Fill and Drain sliders to Holding Registers `0..1` and `2..3`.
4. **Resume Polling:** Resume periodic polling and logging.
