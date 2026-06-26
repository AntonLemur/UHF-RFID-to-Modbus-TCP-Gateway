using System;
using RFIDReaderAPI;
using RFIDReaderAPI.Interface; // Проверьте этот namespace через F12, если подчеркнет
using RFIDReaderAPI.Models;    // Проверьте этот namespace для Tag_Model и GPI_Model
using Modbus.Data;

namespace RFID2Modbus
{
    public class ScadaGateway : IAsynchronousMessage
    {
        private readonly DataStore _dataStore;

        // Передаем ссылку на общую память Modbus через конструктор
        public ScadaGateway(DataStore ds)
        {
            _dataStore = ds;
        }

        // ГЛАВНЫЙ МЕТОД: Сюда прилетает успешно распарсенная метка
        public void OutPutTags(Tag_Model tag)
        {
            string epc = tag.EPC; // Наша метка (например, "112233445566")
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] [RFID -> OutPutTags] Считана метка: {epc}");

            try
            {
                // Нарезаем HEX-строку по 4 символа (2 байта) и переводим в числа ushort
                ushort part1 = Convert.ToUInt16(epc.Substring(0, 4), 16);
                ushort part2 = Convert.ToUInt16(epc.Substring(4, 4), 16);
                ushort part3 = Convert.ToUInt16(epc.Substring(8, 4), 16);

                lock (_dataStore.SyncRoot)
                {
                    // Записываем в Holding Registers (ячейки памяти Modbus 1, 2 и 3)
                    _dataStore.HoldingRegisters[1] = part1;
                    _dataStore.HoldingRegisters[2] = part2;
                    _dataStore.HoldingRegisters[3] = part3;
                }
                Console.WriteLine($"[Modbus] Данные метки {epc} успешно записаны в Holding Registers [1-3].");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Ошибка] Не удалось записать EPC {epc} в Modbus: {ex.Message}");
            }
        }

        // ВТОРОЙ ВАЖНЫЙ МЕТОД: Сюда сыпется лог самого ридера
        public void WriteDebugMsg(string msg)
        {
            Console.WriteLine($"[DEBUG]: {msg}");

            // Наш "план Б" (низкоуровневый перехват сырой строки пакета, если Tag_Model упадет)
            if (msg.Contains("Receive："))
            {
                try
                {
                    string[] parts = msg.Split('：');
                    if (parts.Length > 1)
                    {
                        string rawHex = parts[1];
                        // Если это пакет метки (начинается с AA1200000B...)
                        if (rawHex.StartsWith("AA12"))
                        {
                            // Вырезаем EPC напрямую из HEX-строки кадра (после заголовка длины)
                            string epc = rawHex.Substring(12, 12);
                            Console.WriteLine($"[ПЛАН Б] Перехвачен EPC напрямую из кадра: {epc}");
                        }
                    }
                }
                catch { /* Игнорируем ошибки парсинга строк */ }
            }
        }

        // Заглушки для остальных обязательных методов интерфейса
        public void WriteLog(string msg) => Console.WriteLine($"[LOG]: {msg}");
        public void PortConnecting(string connID) => Console.WriteLine($"[СВЯЗЬ]: Подключение к {connID}...");
        public void PortClosing(string connID) => Console.WriteLine($"[СВЯЗЬ]: Соединение с {connID} закрыто.");
        public void OutPutTagsOver() { }
        public void GPIControlMsg(GPI_Model gpi_model) { }
        public void CameraMsg(Camera_Model camera_model) { }
        public void EventUpload(CallBackEnum type, object param) { }
    }
}
