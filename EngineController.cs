using RJCP.IO.Ports;
using System.Text.RegularExpressions;

namespace SerialPortDemo
{

  
    class EngineController
    {
        public static SerialPortStream SCPort = null;           // COM-порт
        public static string StrReceiver = "";                  // Буфер приёма
        private static bool BlnBusy;                            // Контроллер занят
        public static bool BlnReadCom;                          // Команда завершена
        public static bool BlnStopCommand;                      // Остановить выполнение
        public static bool BlnConnect = false;                  // Флаг подключения
        private static bool BlnSet;                             // Команда set/inquiry
        private static double DblPulseEqui;                     // Пульсовый эквивалент
        private static short sSpeed;                            // Скорость
        private static long lCurrStep;                          // Текущие шаги
        private static double dCurrPosi;                        // Текущая позиция

        public EngineController(string portName) {

            SCPort = new SerialPortStream();

            if (string.IsNullOrEmpty(portName)) throw new InvalidOperationException($"Наименование порта пусто {portName}");

            ConnectPort(portName);

            if (!BlnConnect) throw new InvalidOperationException($"Не удалось подключиться к порту {portName}");

        }
        private void ConnectPort(string portName) 
        {
            if (SCPort.IsOpen) SCPort.Close();


            SCPort.PortName = portName;
            SCPort.BaudRate = 9600;
            SCPort.DataBits = 8;
            SCPort.Parity = Parity.None;
            SCPort.StopBits = StopBits.One;
            SCPort.ReadBufferSize = 2048;
            SCPort.WriteBufferSize = 1024;
            SCPort.DtrEnable = true;
            SCPort.Handshake = Handshake.None;
            SCPort.ReceivedBytesThreshold = 1;
            SCPort.RtsEnable = false;

            SCPort.DataReceived += SCPort_DataReceived;

            try
            {
                SCPort.Open();
                if (SCPort.IsOpen)
                {
                    StrReceiver = "";
                    BlnBusy = true;
                    BlnSet = false;

                    SendCommand("?R\r");
                    Delay(1000);

                    BlnBusy = false;

                    if (StrReceiver.Contains("OK"))
                    {
                        BlnConnect = true;
                        Console.WriteLine("Connected Successfully");
                    }
                    else
                    {
                        BlnConnect = false;
                        Console.WriteLine("Failed to connect");
                    }
                }
            }
            catch (Exception ex)
            {
                BlnConnect = false;
                Console.WriteLine($"Connection error: {ex.Message}");
            }
        }

        private void SCPort_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                string sCurString = SCPort.ReadExisting();
                if (!string.IsNullOrEmpty(sCurString))
                    StrReceiver += sCurString;

                if (BlnSet)
                {
                    if (StrReceiver.EndsWith("OK\n") || StrReceiver.EndsWith("ERR1\n") || StrReceiver.EndsWith("ERR5\n"))
                        BlnReadCom = true;
                }
                else
                {
                    if (StrReceiver.EndsWith("\n"))
                        BlnReadCom = true;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to receive data: {ex.Message}");
            }
        }

        public static void ClosePort()
        {
            if (SCPort.IsOpen) SCPort.Close();
        }

        private void SendCommand(string CommandString)
        {
            if (SCPort.IsOpen)
            {
                SCPort.Write(CommandString);
                SCPort.DiscardOutBuffer();
            }
        }

        private void Delay(int milliSecond = 500)
        {
            BlnReadCom = false;
            BlnStopCommand = false;
            int start = Environment.TickCount;
            while (Math.Abs(Environment.TickCount - start) < milliSecond)
            {
                if (BlnReadCom) { BlnReadCom = false; return; }
                if (BlnStopCommand) return;
            }
        }

        public void SetSpeed()
        {
            Console.Write("Enter new speed (0-255): ");
            sSpeed = Convert.ToInt16(Console.ReadLine());
            if (sSpeed < 0 || sSpeed > 255)
            {
                Console.WriteLine("Speed must be 0-255");
                return;
            }
            if (BlnBusy)
            {
                Console.WriteLine("Connection is busy, please wait.");
                return;
            }

            StrReceiver = "";
            BlnBusy = true;
            BlnSet = true;
            SendCommand("V" + sSpeed + "\r");
            Delay(100);
            BlnBusy = false;

            StrReceiver = "";
            BlnBusy = true;
            BlnSet = false;
            SendCommand("?V\r");
            Delay(100);
            BlnBusy = false;

            if (!string.IsNullOrEmpty(StrReceiver))
            {
                sSpeed = Convert.ToInt16(Regex.Replace(StrReceiver, @"[^0-9]+", ""));
                Console.WriteLine($"Current speed: {sSpeed}");
            }
        }

        public void GetPulseEquivalent()
        {
            Console.Write("Enter numerator: ");
            double num = Convert.ToDouble(Console.ReadLine());
            Console.Write("Enter denominator 1: ");
            double den1 = Convert.ToDouble(Console.ReadLine());
            Console.Write("Enter denominator 2: ");
            double den2 = Convert.ToDouble(Console.ReadLine());

            DblPulseEqui = Math.Round(num / (den1 * den2), 5);
            Console.WriteLine($"Pulse equivalent: {DblPulseEqui}");
        }

        public void MoveXAxis()
        {
            Console.Write("Enter target position: ");
            long target = Convert.ToInt64(Console.ReadLine());
            long lStep = Convert.ToInt64((target - dCurrPosi) / DblPulseEqui);
            string s = lStep > 0 ? "+" + lStep : lStep.ToString();

            StrReceiver = "";
            BlnBusy = true;
            BlnSet = true;
            SendCommand("X" + s + "\r");
            Delay(100);
            BlnBusy = false;

            GetCurrentPosition();
        }

        public void GetCurrentPosition()
        {
            StrReceiver = "";
            BlnBusy = true;
            BlnSet = false;
            SendCommand("?X\r");
            Delay(100);
            BlnBusy = false;

            if (!string.IsNullOrEmpty(StrReceiver))
            {
                lCurrStep = StrReceiver.Substring(5, 1) == "-" ?
                    -Convert.ToInt64(Regex.Replace(StrReceiver, @"[^0-9]+", "")) :
                    Convert.ToInt64(Regex.Replace(StrReceiver, @"[^0-9]+", ""));
                dCurrPosi = lCurrStep * DblPulseEqui;
                Console.WriteLine($"Current position: {dCurrPosi}");
            }
        }

        public void ReturnToOrigin()
        {
            StrReceiver = "";
            BlnBusy = true;
            BlnSet = true;
            SendCommand("HX0\r");
            Delay(1000);
            BlnBusy = false;

            GetCurrentPosition();
        }

        public void StopMoving()
        {
            StrReceiver = "";
            BlnBusy = true;
            BlnSet = true;
            SendCommand("S\r");
            Delay(100);
            BlnStopCommand = true;
            BlnBusy = false;
            Console.WriteLine("Movement stopped.");
        }
    }
}
