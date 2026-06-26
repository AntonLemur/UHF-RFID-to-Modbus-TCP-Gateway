using System;
using System.Net;
using System.Net.Sockets;
using RFIDReaderAPI;
using Modbus.Data;
using Modbus.Device;

namespace RFID2Modbus
{
    internal class Program
    {
        // Таблица для подсчета контрольной суммы CRC16, скопированная вами из Helper_Protocol
        private static ushort[] CRCtable = new ushort[256]
        {
        0, 32773, 32783, 10, 32795, 30, 20, 32785, 32819, 54,
        60, 32825, 40, 32813, 32807, 34, 32867, 102, 108, 32873,
        120, 32893, 32887, 114, 80, 32853, 32863, 90, 32843, 78,
        68, 32833, 32963, 198, 204, 32969, 216, 32989, 32983, 210,
        240, 33013, 33023, 250, 33003, 238, 228, 32993, 160, 32933,
        32943, 170, 32955, 190, 180, 32945, 32915, 150, 156, 32921,
        136, 32909, 32903, 130, 33155, 390, 396, 33161, 408, 33181,
        33175, 402, 432, 33205, 33215, 442, 33195, 430, 420, 33185,
        480, 33253, 33263, 490, 33275, 510, 500, 33265, 33235, 470,
        476, 33241, 456, 33229, 33223, 450, 320, 33093, 33103, 330,
        33115, 350, 340, 33105, 33139, 374, 380, 33145, 360, 33133,
        33127, 354, 33059, 294, 300, 33065, 312, 33085, 33079, 306,
        272, 33045, 33055, 282, 33035, 270, 260, 33025, 33539, 774,
        780, 33545, 792, 33565, 33559, 786, 816, 33589, 33599, 826,
        33579, 814, 804, 33569, 864, 33637, 33647, 874, 33659, 894,
        884, 33649, 33619, 854, 860, 33625, 840, 33613, 33607, 834,
        960, 33733, 33743, 970, 33755, 990, 980, 33745, 33779, 1014,
        1020, 33785, 1000, 33773, 33767, 994, 33699, 934, 940, 33705,
        952, 33725, 33719, 946, 912, 33685, 33695, 922, 33675, 910,
        900, 33665, 640, 33413, 33423, 650, 33435, 670, 660, 33425,
        33459, 694, 700, 33465, 680, 33453, 33447, 674, 33507, 742,
        748, 33513, 760, 33533, 33527, 754, 720, 33493, 33503, 730,
        33483, 718, 708, 33473, 33347, 582, 588, 33353, 600, 33373,
        33367, 594, 624, 33397, 33407, 634, 33387, 622, 612, 33377,
        544, 33317, 33327, 554, 33339, 574, 564, 33329, 33299, 534,
        540, 33305, 520, 33293, 33287, 514
        };

        private static ushort CRC16_CalateByte(byte CheckByte, ushort LastCRC)
        {
            return (ushort)((LastCRC << 8) ^ CRCtable[(LastCRC >> 8) ^ CheckByte]);
        }

        public static byte[] CRC16_8005(byte[] data, int len)
        {
            ushort num = 0;
            for (int i = 0; i < len; i++)
            {
                num = CRC16_CalateByte(data[i], num);
            }
            byte[] bytes = BitConverter.GetBytes(num);
            Array.Reverse((Array)bytes);
            return bytes;
        }

        static void Main(string[] args)
        {
            Console.WriteLine("=== RFID Gateway for MasterSCADA 4D ===");

            // 1. Инициализируем общее хранилище Modbus (память)
            DataStore store = DataStoreFactory.CreateDefaultDataStore();

            // 2. Поднимаем Modbus TCP сервер на порту 502 (для MasterSCADA/mbpoll)
            // Важно: Запускайте Visual Studio от Администратора, чтобы занять 502 порт
            TcpListener slaveListener = new TcpListener(IPAddress.Any, 502);
            ModbusTcpSlave slave = ModbusTcpSlave.CreateTcp(1, slaveListener);
            slave.DataStore = store;
            slave.Listen();
            Console.WriteLine("[Modbus] Сервер успешно запущен на порту 502.");

            // 3. Создаем наш класс-шлюз и передаем ему доступ к Modbus-памяти
            var gateway = new ScadaGateway(store);

            // 4. Параметры подключения к ридеру (или нашему Hercules)
            string readerEndpoint = "127.0.0.1:9090";
            Console.WriteLine($"[RFID] Попытка подключения к ридеру/эмулятору {readerEndpoint}...");

            // 5. Запускаем встроенный в DLL TCP-клиент
            bool success = RFIDReader.CreateTcpConn(readerEndpoint, gateway);

            if (success)
            {
                Console.WriteLine("[RFID] Связь с ридером установлена. Ожидание данных...");

                // Вспомогательный код: Генерируем "Победный HEX" для эмуляции новой метки
                // Давайте сгенерируем кадр для метки AAAABBBBCCCC (6 байт)
                byte[] payload = new byte[] { 0x00, 0x06, 0xAA, 0xAA, 0xBB, 0xBB, 0xCC, 0xCC, 0x30, 0x00, 0x01 };
                byte[] fullFrameWithoutCrc = new byte[] { 0x12, 0x00, 0x00, 0x0B, 0x00, 0x06, 0xAA, 0xAA, 0xBB, 0xBB, 0xCC, 0xCC, 0x30, 0x00, 0x01 };
                byte[] crc = CRC16_8005(fullFrameWithoutCrc, fullFrameWithoutCrc.Length);

                Console.WriteLine("\n--- ДЛЯ ТЕСТА В HERCULES ---");
                Console.WriteLine("Отправьте этот HEX для имитации метки AAAABBBBCCCC:");
                Console.WriteLine("$AA$12$00$00$0B$00$06$AA$AA$BB$BB$CC$CC$30$00$01$" + BitConverter.ToString(crc).Replace("-", "$"));
                Console.WriteLine("----------------------------\n");
            }
            else
            {
                Console.WriteLine("[Ошибка] Не удалось подключиться к ридеру. Проверьте Hercules.");
            }

            Console.WriteLine("Нажмите Enter для завершения работы.");
            Console.ReadLine();
        }
    }
}
