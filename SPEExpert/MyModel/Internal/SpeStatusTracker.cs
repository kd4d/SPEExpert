#nullable enable

using System;
using System.Collections.Generic;
using PgTg.AMP;
using PgTg.Common;
using PgTg.Plugins.Core;
using MeterUnits = PgTg.RADIO.MeterUnits;

namespace SPEExpert.MyModel.Internal
{
    /// <summary>Thread-safe amplifier status and meter snapshot for SPE Expert.</summary>
    internal sealed class SpeStatusTracker
    {
        private const string ModuleName = "SpeStatusTracker";
        private readonly object _lock = new();

        public AmpOperateState AmpState { get; private set; } = AmpOperateState.Unknown;
        public bool IsPtt { get; private set; }
        public bool RadioPtt { get; private set; }

        public double ForwardPower { get; private set; }
        public double SWR { get; private set; } = 1.0;
        public double ReturnLoss { get; private set; } = 99;
        public int Temperature { get; private set; }
        public double Voltage { get; private set; }
        public double Current { get; private set; }
        public int BandNumber { get; private set; }
        public string BandName { get; private set; } = string.Empty;
        public int FaultCode { get; private set; }

        public bool ApplyParse(SpeParseResult p)
        {
            if (!p.IsValid) return false;

            lock (_lock)
            {
                bool changed =
                    AmpState != p.AmpState
                    || IsPtt != p.IsPtt
                    || BandNumber != p.BandNumber
                    || BandName != p.BandName
                    || Math.Abs(ForwardPower - p.ForwardPower) > 0.01
                    || Math.Abs(SWR - p.Swr) > 0.001
                    || Temperature != p.Temperature
                    || Math.Abs(Voltage - p.Voltage) > 0.01
                    || FaultCode != MapFault(p.WarningCode, p.ErrorCode);

                AmpState = p.AmpState;
                IsPtt = p.IsPtt;
                ForwardPower = p.ForwardPower;
                SWR = p.Swr > 0 ? p.Swr : 1.0;
                Temperature = p.Temperature;
                Voltage = p.Voltage;
                Current = p.Current;
                BandNumber = p.BandNumber;
                BandName = p.BandName;
                ReturnLoss = SWR > 1.0 ? 20 * Math.Log10((SWR + 1) / (SWR - 1)) : 99;
                FaultCode = MapFault(p.WarningCode, p.ErrorCode);

                return changed;
            }
        }

        private static int MapFault(string warn, string err)
        {
            if (!string.IsNullOrEmpty(err) && err != "N")
                return err[0];
            if (!string.IsNullOrEmpty(warn) && warn != "N")
                return warn[0];
            return 0;
        }

        public AmplifierStatusData GetAmplifierStatus()
        {
            lock (_lock)
            {
                return new AmplifierStatusData
                {
                    OperateState = AmpState,
                    IsPttActive = IsPtt,
                    BandNumber = BandNumber,
                    BandName = BandName,
                    FaultCode = FaultCode,
                    FirmwareVersion = "",
                    SerialNumber = "",
                    ForwardPower = ForwardPower,
                    SWR = SWR,
                    ReturnLoss = ReturnLoss,
                    Temperature = Temperature
                };
            }
        }

        /// <summary>
        /// Keys for the Device Control panel and /device WebSocket when a control definition is
        /// provided. SPE Expert uses binary commands; this plugin exposes <see cref="GetDeviceData"/>
        /// for WebSocket consumers and returns null from <c>GetDeviceControlDefinition()</c>.
        /// </summary>
        public Dictionary<string, object> GetDeviceData()
        {
            lock (_lock)
            {
                return new Dictionary<string, object>
                {
                    ["ON"] = AmpState != AmpOperateState.Unknown && AmpState != AmpOperateState.Standby ? 1 : 0,
                    ["OS"] = AmpState == AmpOperateState.Operate || AmpState == AmpOperateState.Transmit ? 1 : 0,
                    ["FL"] = FaultCode > 0 ? 1 : 0,
                    ["FaultDesc"] = FaultCode > 0 ? $"Fault code {FaultCode}" : string.Empty,
                    ["BN"] = BandNumber
                };
            }
        }

        public Dictionary<MeterType, MeterReading> GetMeterReadings()
        {
            lock (_lock)
            {
                bool isTransmitting = RadioPtt || IsPtt;
                double fwd = isTransmitting ? ForwardPower : 0;
                double swr = isTransmitting ? SWR : 1.0;
                double rl = isTransmitting ? ReturnLoss : 99;

                return new Dictionary<MeterType, MeterReading>
                {
                    [MeterType.ForwardPower] = new MeterReading(MeterType.ForwardPower, fwd, MeterUnits.Watts),
                    [MeterType.SWR] = new MeterReading(MeterType.SWR, swr, MeterUnits.SWR),
                    [MeterType.ReturnLoss] = new MeterReading(MeterType.ReturnLoss, rl, MeterUnits.Db),
                    [MeterType.Temperature] = new MeterReading(MeterType.Temperature, Temperature, MeterUnits.DegreesC),
                    [MeterType.TunerForwardPower] = new MeterReading(MeterType.TunerForwardPower, 0, MeterUnits.Watts),
                    [MeterType.TunerSWR] = new MeterReading(MeterType.TunerSWR, 1.0, MeterUnits.SWR),
                    [MeterType.TunerReturnLoss] = new MeterReading(MeterType.TunerReturnLoss, 99, MeterUnits.Db)
                };
            }
        }

        public void ZeroMeterValues()
        {
            lock (_lock)
            {
                ForwardPower = 0;
                SWR = 1.0;
                ReturnLoss = 99;
                Temperature = 0;
            }
        }

        public bool SetRadioPtt(bool isPtt)
        {
            lock (_lock)
            {
                if (RadioPtt != isPtt)
                {
                    Logger.LogVerbose(ModuleName, $"RadioPtt: {RadioPtt} -> {isPtt}");
                    RadioPtt = isPtt;
                    return true;
                }
            }

            return false;
        }
    }
}
