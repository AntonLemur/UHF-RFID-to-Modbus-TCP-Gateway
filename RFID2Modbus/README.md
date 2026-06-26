# UHF RFID to Modbus TCP Gateway (High-Performance Industrial Integration)

An industrial-grade gateway written in C# (.NET Framework 4.8) that bridges proprietary UHF RFID readers with industrial automation systems (SCADA, PLC) via the standard **Modbus TCP** protocol.

This project was built using **reverse-engineering** of a closed-source proprietary SDK (`RFIDReaderAPI.dll`) that lacked documentation and used an encapsulated Serial-over-Ethernet protocol.

---

## 🚀 Features
* **Asynchronous High-Throughput Architecture:** Utilizes an internal thread-safe callback queue (`CallBackQueue`) to handle high-velocity tag reads without blocking the TCP socket.
* **Low-Level Protocol Parsing:** Full implementation of custom `ControlWord` bitmasking and custom `CRC16-8005` checksum validation.
* **Industrial Compatibility:** Acts as a **Modbus TCP Slave** (Port 502/5020), mapping binary-packed EPC tag data directly into standard `Holding Registers` for easy integration with platforms like **MasterSCADA 4D**, Siemens WinCC, or Ignition.
* **Cross-Platform Test Environment:** Verified in a multi-OS environment (Windows 10 inside VirtualBox acting as the Gateway, Linux acting as the Modbus Master via `mbpoll`).

---

## 🛠️ The Reverse-Engineering Journey

Since the manufacturer's SDK was undocumented and tailored only for Windows-based UI logging, the library was decompiled and analyzed to extract the core networking and parsing logic. 

### 1. Data Flow Architecture
Through static analysis, the internal pipeline of the proprietary library was mapped:
`Hardware (TCP 9090)` ➡️ `TcpConnect.StartReceive()` ➡️ `BaseConnect.StartProcess()` (CRC check) ➡️ `CallBackQueue.Enqueue()` ➡️ `BaseConnect.ProcessCallBack()` ➡️ `IAsynchronousMessage.OutPutTags()`

### 2. Proprietary Frame Structure (ISO 18000-6C / UHF)
The binary packet structure encapsulating the RFID payload was successfully decoded:

| Byte Offset | Field Name | Description |
|---|---|---|
| `0` | **Start Byte** | Always `0xAA` (Signals the start of a frame) |
| `1 - 2` | **Control Word (CW)** | Bitmask directing the packet traffic (e.g., `0x1200` triggers Active Upload for Tags) |
| `3 - 4` | **Data Length** | Big-Endian `ushort` specifying the size of the payload |
| `5 - End-2` | **Payload** | Packed RFID Tag data (`EPC Length` + `EPC` + `PC` + `Antenna ID`) |
| `End-1 - End`| **CRC16** | Custom `CRC16-8005` checksum verified via internal lookup table |

---

## 💻 Code Architecture Overview

The gateway is built on top of a clean decoupling pattern using the manufacturer's asynchronous messaging interface:

* **`ScadaGateway.cs`**: Implements `IAsynchronousMessage`. Intercepts the fully-parsed `Tag_Model` objects from the internal queue, extracts the hexadecimal EPC code, and packs it into 16-bit Modbus registers (`ushort`).
* **`Program.cs`**: Instantiates the `DataStore` (shared memory), fires up the `ModbusTcpSlave` engine on port 502, and binds the passive asynchronous listener to the virtualized RFID reader endpoint.

### EPC Binary Mapping to Modbus Registers:
To preserve memory and comply with industrial PLC standards, the hexadecimal EPC string (e.g., `AAAABBBBCCCC`) is sliced into 4-character pairs (2 bytes each) and stored as integer values:
* `HoldingRegister[1]` ➡️ `0xAAAA` (Decimal: 43690)
* `HoldingRegister[2]` ➡️ `0xBBBB` (Decimal: 48059)
* `HoldingRegister[3]` ➡️ `0xCCCC` (Decimal: 52428)

---

## 🧪 Simulation & Testing Verification

The entire ecosystem was tested and proven reliable without accessing physical hardware by deploying a digital twin simulation:

1. **Hardware Emulation:** **Hercules SETUP utility** (TCP Server, Port 9090) was used to stream valid raw binary streams with custom-calculated CRCs.
2. **Heartbeat Dialogue:** The gateway successfully negotiated native heartbeat packets (`Keep-Alive`) with the emulator, generating responses in real-time.
3. **SCADA Client Simulation:** Linux-native **`mbpoll`** utility successfully connected to the gateway's port 502 from a separate subnet, fetching the exact binary-packed data.

### Expected `mbpoll` Output:
```bash
\$ mbpoll -m tcp -a 1 -r 1 -c 6 192.168.56.101
Protocol configuration: ModBus TCP
Slave configuration...: address = [1]
                        start reference = 1, count = 6
Communication.........: 192.168.56.101, port 502, t/o 1.00 s

-- Polling slave 1... (Ctrl-C to stop): 	43690: 	48059: 	52428: 	0: 	0: 	0
```
*Verification: Converting `43690`, `48059`, and `52428` back to HEX yields `0xAAAA`, `0xBBBB`, `0xCCCC` — confirming 100% data integrity across the entire bridge.*

![mbpoll output](images/mbpoll.png)
---f
## 📋 Requirements
* Windows 10 / Windows Server (or Linux via Mono Runtime)
* .NET Framework 4.8
* Proprietary `RFIDReaderAPI.dll` (Not included in repo due to licensing)
