using AisCommunication.Shared;
using ClickHouse.Driver;
using Microsoft.Extensions.Configuration;
using System.Collections.Concurrent;

namespace StreamAIS
{
    internal class ClickHouseConsumer : AbstractConsumer, IDisposable
    {
        private static readonly string[] historyColumns = new string[]
        {
            "SessionStartTime", "SessionElapsedMillis",
            "MMSI", "RepeatIndicator", "AisMessageType",
            "Position_Lat", "Position_Long", "Position_Accuracy",
            "Position_NavigationStatus", "Position_RateOfTurn",
            "Position_CourseOverGround", "Position_SpeedOverGround",
            "Position_TrueHeading", "Position_Timestamp",
            "Position_SpecialManeuverIndicator", "Ship_Name", "Ship_TypeId",
            "Ship_Dimension_A", "Ship_Dimension_B",
            "Ship_Dimension_C", "Ship_Dimension_D",
            "Ship_CallSign", "Ship_IMO", "Ship_ETA_Min",
            "Ship_ETA_Hour", "Ship_ETA_Day", "Ship_ETA_Month",
            "Ship_MaxStaticDraught", "Ship_DestinationName",
            "Ship_VendorIdName", "Ship_VendorIdSerial", "Ship_VendorIdModel",
            "Safety_Text", "Safety_DestinationID", "Safety_Retransmission"
        };

        private readonly ClickHouseClient chClient;
        private readonly ConcurrentQueue<object[]> queue;

        private readonly int minBatchSize;
        private TimeSpan batchInterval;
        private int queueCount;

        private DateTime sessionStart;
        private bool disposedValue;
        
        public ClickHouseConsumer(IConfiguration configuration, ClickHouseClient chClient) : base(configuration)
        {
            this.chClient = chClient;
            this.queue = new ConcurrentQueue<object[]>();

            this.minBatchSize = configuration.GetValue<int>("Clickhouse:MinBatchSize");

            double historyIntervalSec = configuration.GetValue<double>("Clickhouse:BatchIntervalSec");
            this.batchInterval = TimeSpan.FromSeconds(historyIntervalSec);
        }

        public override async Task ConsumingLoop()
        {
            this.sessionStart = DateTime.UtcNow;

            using (PeriodicTimer timer = new PeriodicTimer(batchInterval))
            {
                while (await timer.WaitForNextTickAsync())
                {
                    while (queueCount < minBatchSize) { /* wait to fill... */ }

                    await chClient.InsertBinaryAsync("AIS_History", historyColumns, queue);

                    queue.Clear();
                    Interlocked.Add(ref queueCount, queueCount * -1);
                }
            }
        }

        public void CollectEntry(AISResult aisRes)
        {
            object[] entry = ConvertAisToObject(aisRes);
            entry[0] = sessionStart;
            entry[1] = (long)((DateTime.UtcNow - sessionStart).TotalMilliseconds);

            queue.Enqueue(entry);
            Interlocked.Increment(ref queueCount);
        }

        private static object[] ConvertAisToObject(AISResult aismsg)
        {
            object[] result = new object[35];

            result[2] = aismsg.UserMMSI;
            result[3] = aismsg.Repeated;

            if (aismsg.Position != null)
            {
                result[4] = 1;

                result[5] = aismsg.Position.Latitude;
                result[6] = aismsg.Position.Longitude;
                result[7] = aismsg.Position.PositionAccuracy;
                result[8] = aismsg.Position.NavigationalStatus;
                result[9] = aismsg.Position.RateOfTurn;
                result[10] = aismsg.Position.Cog;
                result[11] = aismsg.Position.Sog;
                result[12] = aismsg.Position.TrueHeading;
                result[13] = aismsg.Position.TimeStopSeconds;
                result[14] = aismsg.Position.SpecialManeuver;
            }
            else if (aismsg.ShipData != null)
            {
                result[4] = 5;

                result[15] = aismsg.ShipData.Name;
                result[16] = aismsg.ShipData.ShipType;
                result[17] = aismsg.ShipData.DimA;
                result[18] = aismsg.ShipData.DimB;
                result[19] = aismsg.ShipData.DimC;
                result[20] = aismsg.ShipData.DimD;

                result[21] = aismsg.ShipData.CallSign;
                result[22] = aismsg.ShipData.IMONumber;

                result[23] = aismsg.ShipData.EtaMinute;
                result[24] = aismsg.ShipData.EtaHour;
                result[25] = aismsg.ShipData.EtaDay;
                result[26] = aismsg.ShipData.EtaMonth;

                result[27] = aismsg.ShipData.MaxStaticDraught;
                result[28] = aismsg.ShipData.Destination;

                result[29] = aismsg.ShipData.VendorIdName;
                result[30] = aismsg.ShipData.VendorIdSerial;
                result[31] = aismsg.ShipData.VendorIdModel;
            }
            else //if safety != null
            {
                result[4] = 12;

                result[32] = aismsg.Safety.Text;
                result[33] = aismsg.Safety.DestinationMMSI;
                result[34] = aismsg.Safety.Retransmission;
            }

            return result;
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!disposedValue)
            {
                if (disposing)
                {
                    chClient.Dispose();
                    queue.Clear();
                }
                disposedValue = true;
            }
        }

        public void Dispose()
        {
            Dispose(disposing: true);
            GC.SuppressFinalize(this);
        }
    }
}
