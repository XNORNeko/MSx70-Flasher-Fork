using System;
using System.Collections.Generic;
using System.Globalization;

namespace MSx70_Flasher
{
    //English names for the fault locations of MSV70 and MSS70, numbers from the SGBD table FOrtTexte.
    //A code that is missing here shows the German text of the SGBD.
    public static class FaultTexts
    {
        public static readonly Dictionary<int, string> Faults = Parse(@"
29CC Misfire on several cylinders
29CD Misfire cylinder 1
29CE Misfire cylinder 2
29CF Misfire cylinder 3
29D0 Misfire cylinder 4
29D1 Misfire cylinder 5
29D2 Misfire cylinder 6
29D9 Misfire at low fuel level
29DA Crankshaft sensor: tooth error learning
29DB Rough running: segment time measurement
29DC Cylinder shut off (injection)
29E0 Fuel mixture control bank 1
29E1 Fuel mixture control bank 2
29F4 Catalyst efficiency bank 1
29F5 Catalyst efficiency bank 2
29FF Secondary air system
2A00 Secondary air system
2A01 Secondary air valve: mechanical
2A02 Secondary air valve: control
2A03 Secondary air pump relay: control
2A04 Secondary air mass meter: not plausible
2A07 Secondary air valve: mechanical
2A12 DMTL valve: control
2A13 DMTL leak diagnosis pump: control
2A15 DMTL: small leak
2A16 DMTL: very small leak
2A17 DMTL: system fault
2A18 DMTL heater: control
2A19 Tank vent valve: control
2A1A Tank vent system: function
2A1B Fuel filler cap
2A1C Fuel level: not plausible
2A2E Fuel mixture control bank 1
2A2F Fuel mixture control bank 2
2A30 Valvetronic eccentric shaft sensor: supply voltage
2A31 Valvetronic eccentric shaft sensor: main sensor
2A32 Valvetronic eccentric shaft sensor: reference sensor
2A33 Valvetronic eccentric shaft sensor: main sensor
2A34 Valvetronic eccentric shaft sensor: reference sensor
2A35 Valvetronic eccentric shaft sensor: main sensor
2A36 Valvetronic eccentric shaft sensor: reference sensor
2A37 Valvetronic eccentric shaft sensor: not plausible
2A38 Valvetronic: moves too heavily
2A39 Valvetronic: adjustment range (end stops)
2A3A Valvetronic: internal fault
2A3B Valvetronic motor: turning direction
2A3C Valvetronic relay: control
2A3D Valvetronic motor: control
2A3E Valvetronic motor: overload
2A3F Valvetronic motor: supply voltage
2A40 Valvetronic: thermal overload protection
2A41 Valvetronic: electrical overload protection
2A42 Valvetronic: position at restart not plausible
2A43 Valvetronic: thermal overload protection, warning level
2A44 Valvetronic: power limited
2A45 Valvetronic motor: not plausible
2A46 Valvetronic: learning
2A47 Valvetronic eccentric shaft sensor: not plausible
2A80 Intake VANOS: control
2A81 Intake VANOS 2: control
2A82 Intake VANOS
2A85 Exhaust VANOS: control
2A86 Exhaust VANOS 2: control
2A87 Exhaust VANOS: mechanical
2A92 Exhaust VANOS 1: control
2A93 Intake VANOS: control
2A94 Crankshaft sensor: signal
2A95 Crankshaft sensor: synchronisation
2A96 Crankshaft sensor: tooth error
2A97 Crankshaft sensor: gap error
2A98 Crankshaft to intake camshaft: correlation
2A99 Crankshaft to exhaust camshaft: correlation
2A9A Intake camshaft sensor: signal
2A9B Exhaust camshaft sensor: signal
2A9C Crankshaft sensor: electrical
2A9E Intake camshaft sensor: synchronisation
2A9F Exhaust camshaft sensor: synchronisation
2AA0 Intake camshaft sensor: signal
2AA1 Exhaust camshaft sensor: signal
2AA2 Intake camshaft sensor: gap lost
2AA3 Exhaust camshaft sensor: gap lost
2AA4 Intake camshaft sensor: tooth error
2AA5 Exhaust camshaft sensor: tooth error
2AA6 Intake camshaft sensor 2: tooth error
2AA7 Exhaust camshaft sensor 2: tooth error
2AA8 DISA motor 1: control
2AA9 DISA motor 2: control
2AAA DISA: not plausible
2AAB DISA 1: self test
2AAC DISA 2: self test
2AAD Fuel pump: emergency shut off
2AAE Fuel pump
2AB2 DME internal fault: RAM
2AB3 DME internal fault: checksum
2AB4 DME internal fault: RAM checksum
2AB5 DME internal fault: knock sensor chip
2AB6 DME internal fault: output stage chip
2AC1 Exhaust sound flap: control
2AC6 SPORT button: signal
2AC7 SPORT button light: electrical
2ACB DME main relay: control
2ACC DME main relay: switching delay
2AD0 Gearbox control
2ADF Idle control: engine speed
2AE0 Idle control at cold start: not plausible
2AE1 Power demand at idle too high
2AE4 Crankcase breather heater relay: control
2AE5 Idle valve: open position
2AE6 Idle valve: closed position
2AE7 Idle valve: mechanical
2C24 O2 sensors before cat: swapped
2C27 O2 sensor before cat bank 1: system check
2C28 O2 sensor before cat bank 2: system check
2C2B O2 sensor before cat bank 1: system check
2C2C O2 sensor before cat bank 2: system check
2C2D O2 sensor before cat bank 1: overrun check
2C2E O2 sensor before cat bank 2: overrun check
2C31 O2 sensor before cat bank 1: trim control
2C32 O2 sensor before cat bank 2: trim control
2C37 O2 sensor before cat bank 1: heater coupling into the signal
2C38 O2 sensor before cat bank 2: heater coupling into the signal
2C39 O2 sensor before cat bank 1: slow response
2C3A O2 sensor before cat bank 2: slow response
2C3B O2 sensor before cat bank 1: not connected
2C3C O2 sensor before cat bank 2: not connected
2C3D O2 sensor before cat bank 1: wiring fault
2C3E O2 sensor before cat bank 2: wiring fault
2C3F DME internal fault: O2 sensor chip bank 1
2C40 DME internal fault: O2 sensor chip bank 2
2C41 DME internal fault: O2 sensor bank 1
2C42 DME internal fault: O2 sensor bank 2
2C6A O2 sensors after cat: swapped
2C6B O2 sensor after cat bank 1: system check
2C6C O2 sensor after cat bank 2: system check
2C6D O2 sensor after cat bank 1: aging
2C6E O2 sensor after cat bank 2: aging
2C6F O2 sensor after cat bank 1: signal at full load
2C70 O2 sensor after cat bank 2: signal at full load
2C73 O2 sensor after cat bank 1: signal
2C74 O2 sensor after cat bank 2: signal
2C75 O2 sensor after cat bank 1: signal
2C76 O2 sensor after cat bank 2: signal
2C77 O2 sensor after cat bank 1: signal
2C78 O2 sensor after cat bank 2: signal
2C79 O2 sensor after cat bank 1: signal
2C7A O2 sensor after cat bank 2: signal
2C7B O2 sensor after cat bank 1: signal
2C7C O2 sensor after cat bank 2: signal
2C7E O2 sensor after cat bank 1: trim control
2C7F O2 sensor after cat bank 2: trim control
2C92 Exhaust temperature sensor: electrical
2C93 Exhaust temperature sensor: not plausible
2C9C O2 sensor heater before cat bank 1: control
2C9D O2 sensor heater before cat bank 2: control
2C9E O2 sensor heater after cat bank 1: control
2C9F O2 sensor heater after cat bank 2: control
2CA6 O2 sensor heater before cat bank 1: function
2CA7 O2 sensor heater before cat bank 2: function
2CA8 O2 sensor heater after cat bank 1: function
2CA9 O2 sensor heater after cat bank 2: function
2CEC Throttle: sticks for a short time
2CED Throttle: stuck
2CEE Throttle: moves too heavily
2CEF Throttle motor: control
2CF6 Throttle position sensor 1: does not match the air mass
2CF7 Throttle position sensor 2: does not match the air mass
2CF9 Throttle position sensor 1
2CFA Throttle position sensor 2
2CFB Throttle: learned value
2CFC Throttle: start check
2CFD Throttle: learned value missing
2CFE Throttle: continuous learning
2D06 Air mass system
2D07 Throttle
2D09 Throttle
2D0F Air mass meter: signal
2D1B Pedal sensor 1: signal
2D1C Pedal sensor 2: signal
2D1D Pedal sensor 1: supply voltage
2D1E Pedal sensor 2: supply voltage
2D1F Pedal sensor: signal
2D20 Pedal sensor: signal 1 and signal 2 do not match
2D28 Manifold differential pressure sensor: signal
2D29 Manifold differential pressure sensor: not plausible
2D2A Manifold differential pressure sensor: learning
2D50 DME internal fault: cruise control monitor
2D51 Air path monitor
2D52 DME internal fault: engine speed monitor
2D53 DME internal fault: rev limit monitor
2D54 DME internal fault: rev limit monitor, reset
2D55 DME internal fault: pedal monitor
2D56 DME internal fault: idle control monitor
2D57 DME internal fault: external torque request monitor
2D58 DME internal fault: target torque monitor
2D59 DME internal fault: actual torque monitor
2D5A Engine torque limit monitor
2D5B DME internal fault: torque monitor
2D5C DME internal fault: hardware monitor
2D5F Reset
2DB5 Cruise control: signal
2DB6 Cruise control: steering wheel buttons
2DB7 Cruise control: data transfer timeout
2DBE Active cruise control: blocked for this drive
2DC0 Driving dynamics management (LDM)
2DC3 Terminal 15 monitor
2DC5 Torque request over CAN: not plausible
2DC6 Fuel level: not plausible
2DC8 CAN message missing: gearbox (EGS 1)
2DC9 CAN message missing: gearbox (EGS 2)
2DCC CAN message missing: ASC/DSC (ASC 1)
2DCD CAN message missing: ASC/DSC (ASC 3)
2DCE CAN message missing: ASC/DSC (ASC 4)
2DD0 CAN message missing: instrument cluster (2)
2DD1 CAN message missing: instrument cluster (3)
2DD2 CAN message missing: steering angle sensor
2DD3 CAN message missing: SMG
2DD4 CAN message missing: TxU
2DD5 CAN message missing: fuel pump module
2DE0 CAN message missing: fuel pump module
2DE1 Fuel level sensor: left
2DE2 Fuel level sensor: right
2DE3 CAN message missing: instrument cluster (7)
2DEB Power management: electrical system monitor
2DEC Power management: battery monitor
2DED Power management: closed-circuit current monitor
2E18 Ignition cylinder 1
2E19 Ignition cylinder 2
2E1A Ignition cylinder 3
2E1B Ignition cylinder 4
2E1C Ignition cylinder 5
2E1D Ignition cylinder 6
2E24 Ignition coil cylinder 1
2E25 Ignition coil cylinder 2
2E26 Ignition coil cylinder 3
2E27 Ignition coil cylinder 4
2E28 Ignition coil cylinder 5
2E29 Ignition coil cylinder 6
2E30 Injector cylinder 1: control
2E31 Injector cylinder 2: control
2E32 Injector cylinder 3: control
2E33 Injector cylinder 4: control
2E34 Injector cylinder 5: control
2E35 Injector cylinder 6: control
2E68 Knock sensor 1: signal
2E69 Knock sensor 2: signal
2E6A Knock sensor 3: signal
2E77 Ignition: supply voltage
2E7C Bit-serial data line (BSD): signal
2E81 Electric water pump: speed deviation
2E82 Electric water pump: shut off
2E83 Electric water pump: reduced power
2E84 Electric water pump: communication
2E85 Electric water pump: communication
2E8B Battery sensor (IBS): signal
2E8C Battery sensor (IBS): function
2E8D Battery sensor (IBS): signal transfer
2E8E Battery sensor (IBS): communication
2E96 Alternator: under-excited
2E97 Alternator
2E98 Alternator: communication
2E9F Oil condition sensor
2EA1 Oil condition sensor: communication
2EE0 Coolant temperature sensor: signal
2EE1 Coolant temperature sensor: not plausible
2EE2 Coolant temperature sensor: not plausible, signal does not change
2EE3 Coolant temperature sensor: not plausible, changes too fast
2EEA Radiator outlet temperature sensor: signal
2EEB Radiator outlet temperature sensor: not plausible, changes too fast
2EEC Radiator outlet temperature sensor: not plausible
2EF4 Map thermostat: mechanical
2EF5 Map thermostat: control
2EFE Electric fan: control
2EFF Electric fan: self test
2F08 Intake air temperature sensor: signal
2F09 Intake air temperature sensor: not plausible
2F0D Radiator shutter: control
2F0F Radiator shutter: self test (MSS70: lower shutter)
2F12 A/C compressor: control
2F44 EWS: tamper protection
2F45 EWS to DME connection
2F46 EWS: rolling code storage
2F47 EWS: permanent DME fault
2F4E Vehicle speed: signal
2F4F Vehicle speed: not plausible
2F58 Automatic start: control
2F63 Brake light switch: not plausible
2F64 Brake light test switch: not plausible
2F65 Brake booster: system check
2F66 Brake booster: electrical
2F67 Clutch switch: signal
2F6C Exhaust flap: control
2F71 E-box fan: control
2F76 Ambient pressure sensor: signal
2F77 Ambient pressure sensor: not plausible
2F7B Oil pressure switch: not plausible
2F80 Engine off time: not plausible
2F85 DME internal fault: inside temperature sensor
2F8F Accelerator and brake pedal: not plausible
2F94 Fuel pump relay: control
2F99 Outside temperature sensor: not plausible
2F9A Outside temperature sensor: communication
2F9E Oil level sensor
2FA3 Coding missing
2FA4 Wrong data set
2FC6 Energy saving mode active
2FDA Crankcase breather: system check
2FDB Crankcase breather: electrical
CD87 PT-CAN communication
CD8B Local CAN communication
CD8F PT-CAN communication
CD94 CAN message missing: outside temperature (310)
CD95 CAN message missing: cruise control stalk (194)
CD96 CAN message missing: torque request ACC (B7)
CD97 CAN message missing: torque request active steering (B9)
CD98 CAN message missing: torque request DSC (B6)
CD99 CAN message missing: torque request gearbox (B5)
CD9A CAN message missing: torque request SMG (BD)
CD9B CAN message missing: vehicle mode (315)
CD9C CAN message missing: speed (1A0)
CD9D CAN message missing: gearbox data (BA)
CD9E CAN message missing: gearbox data 2 (1A2)
CD9F CAN message missing: mileage (330)
CDA0 CAN message missing: terminal status (130)
CDA1 CAN message missing: steering angle (C4)
CDA2 CAN message missing: battery voltage (3B4)
CDA3 CAN message missing: charge voltage (334)
CDA4 CAN message missing: ARS status (1AC)
CDA5 CAN message missing: DSC status (19E)
CDA6 CAN message missing: fuel pump module status (335)
CDA7 CAN message missing: reverse gear (3B0)
CDA8 CAN message missing: instrument cluster status (1B4)
CDA9 CAN message missing: A/C status (1B5)
CDAA CAN message missing: fuel pump crash shut off (135)
CDAB CAN message missing: light status (21A)
CDAC CAN message missing: water valve status (3B5)
CDAD CAN message missing: wheel torque request (BF)
CDAE CAN message missing: time and date (2F8)
CDAF CAN message missing: trailer status (2E4)
CDB0 CAN message missing: gearbox display data");

        //Conditions stored with a fault, numbers from the SGBD table FUmweltTexte
        public static readonly Dictionary<int, string> Conditions = Parse(@"
5800 Time since start
5801 Ambient pressure
5802 Lambda control state bank 1
5803 Lambda control state bank 2
5804 Calculated load
5805 Coolant temperature
5806 Short term trim bank 1
5807 Long term trim bank 1
5808 Short term trim bank 2
5809 Long term trim bank 2
580A Fuel pressure
580B Manifold pressure
580C Engine speed
580D Vehicle speed
580E Ignition angle cylinder 1
580F Intake air temperature
5810 Air flow
5811 Engine speed
5812 Measured air mass
5813 Relative load
5814 Pedal position
5815 Battery voltage
5816 Lambda target
5817 Outside temperature
5818 Calculated air mass
5819 Engine speed
581A Intake camshaft
581B Intake camshaft target
581C Exhaust camshaft
581D Exhaust camshaft target
581E Intake air temperature
581F Engine temperature
5820 Radiator outlet temperature
5821 DME inside temperature
5822 Oil temperature
5823 Engine off time
5824 Outside temperature
5825 Engine off time
5826 Throttle sensor 1
5827 O2 heater before cat 1
5828 O2 heater before cat 2
5829 O2 heater after cat 1
582A O2 heater after cat 2
582B Torque request over CAN
582C Failed SPI write checks O2 sensor before cat bank 1
582D Failed SPI write checks O2 sensor before cat bank 2
582E Time constant adaptation O2 sensor before cat bank 1
582F Time constant adaptation O2 sensor before cat bank 2
5830 Average signal amplitude O2 sensor before cat bank 1
5831 Average signal amplitude O2 sensor before cat bank 2
5832 Engine state
5833 Outside temperature at start
5834 Ambient pressure
5836 Engine speed change
5837 OBD-I fault status before cat bank 1
5838 OBD-I fault status before cat bank 2
5839 Throttle limp home state
583A Intake air temperature at start
583B Fuel level
583C Voltage terminal 87
583D Reset source
583E Engine speed at reset
583F Throttle target
5840 CPU load at reset
5841 DME inside temperature sensor voltage
5843 Pedal sensor 1 supply
5845 O2 sensor voltage before cat 1
5846 Pedal sensor 1 voltage
5847 Pedal sensor 2 voltage
5848 O2 sensor voltage before cat 2
5849 O2 sensor voltage after cat 1
584A Voltage terminal 15 raw
584B O2 sensor voltage after cat 2
584C Throttle sensor 2 voltage
584D Tank vent flow target
584E Throttle sensor 1 voltage
584F Air mass meter voltage
5850 Engine temperature sensor voltage
5851 Intake air temperature sensor voltage
5852 Radiator outlet temperature sensor voltage
5853 Voltage terminal 87 raw
5854 Pedal sensor 2 supply
5855 Average bank 1
5856 Average bank 2
5858 Throttle position
5859 DMTL current reference leak
585A DMTL current large leak
585B DMTL current at the end
585C O2 sensor resistance after cat 1
585D O2 sensor resistance after cat 2
585E Resistance O2 sensor after cat bank 1, low byte
585F Resistance O2 sensor after cat bank 2, low byte
5860 O2 sensor resistance before cat 1
5861 O2 sensor resistance before cat 2
5863 Resistance O2 sensor before cat bank 1, low byte
5864 Resistance O2 sensor before cat bank 2, low byte
5865 Oil level average
5866 Oil level
5867 Mileage
5868 Registered standby consumers, part 1
5869 Registered standby consumers, part 2
586A Battery voltage (IBS)
586B Time with closed-circuit current 80 - 200 mA
586C Time with closed-circuit current 200 - 1000 mA
586D Rough road counter
586E Time with closed-circuit current above 1000 mA
5870 Ambient pressure sensor voltage
5871 Lambda target bank 1
5873 Lambda target bank 2
5874 Voltage of the DMTL current measurement
5876 Average diagnosis value, minimum air mass
5877 Difference between maximum and minimum, secondary air
5878 Lambda shift trim control bank 1
5879 Lambda shift trim control bank 2
587A Cruise control state
587C DME state
587D Symptom in fuel cut, O2 sensor before cat bank 1
587E Symptom in fuel cut, O2 sensor before cat bank 2
587F Electric fan duty cycle
5880 Radiator shutter duty cycle
5881 Gear
5882 Engine temperature at start
5883 Knock voltage cylinder 1
5885 Knock voltage cylinder 3
5886 Knock voltage cylinder 6
5888 Knock voltage cylinder 4
5889 Lambda bank 1
588A Lambda bank 2
588B Time since start
588C O2 sensor temperature before cat 1
588D DMTL leak test time
588E DMTL pump test current
588F O2 sensor temperature before cat 2
5891 Torque request at the clutch
5893 Torque reduction at gear change, fast
5894 Symptom O2 sensor heater before cat bank 1
5895 Symptom O2 sensor heater before cat bank 2
5896 Exhaust temperature after cat 1
5897 Exhaust temperature after cat 2
5898 Alternator target voltage
5899 DISA position
589B Voltage offset signal path CJ120 1
589C Voltage offset signal path CJ120 2
589E Valvetronic relay state
589F Valvetronic angle
58A0 Valvetronic target
58A1 Duty cycle
58A2 Valvetronic motor current
58A3 Valvetronic motor temperature
58A4 Valvetronic supply voltage
58A5 Valvetronic sensor supply
58A6 Valvetronic sensor difference
58A7 Valvetronic output stage temperature
58A8 Engine off time
58A9 Monitor processor resets
58AA Main processor resets
58AB Throttle sensor 1 deviation from the model
58AC Throttle sensor 2 deviation from the model
58AD Pedal sensor 1
58AF Fuel request to the pump
58B0 Throttle learning step
58B1 Spark duration cylinder 1
58B2 Spark duration cylinder 5
58B3 Spark duration cylinder 3
58B4 Spark duration cylinder 6
58B5 Spark duration cylinder 2
58B6 Spark duration cylinder 4
58B7 Brake pressure
58B8 Engine speed (monitor)
58B9 Pedal position (monitor)
58BC Air mass (monitor)
58BD Model air mass filtered (monitor)
58BF Relative torque request from MSR over CAN
58C0 Engine speed substitute value, monitoring
58C1 Rough running segment time
58C7 Idle target speed deviation, monitoring
58C8 I-part of torque difference, monitoring and model
58C9 I-part idle, passive ramp active
58CA PD-part idle control, slow
58CB PD-part idle control, fast
58CC Torque loss (monitor)
58CD Torque loss deviation, monitoring
58CE Carrier byte switch states
58CF Target torque (monitor)
58D0 Actual torque (monitor)
58D1 Actual torque
58D4 Deviation of maximum clutch torque, monitoring
58D6 Deviation of minimum clutch torque, monitoring
58D9 Main processor fault
58DA Monitor processor fault
58DB Fault bit field, high byte
58DC Fault bit field, low byte
58DF SPORT button voltage
58E0 Throttle model correction (factor)
58E1 Throttle model correction (offset)
58E2 Intake valve model correction (factor)
58E3 Intake valve model correction (offset)
58E4 Operating mode
58E5 Highest engine speed with misfires
58E6 Highest load with misfires
58E7 Lowest load with misfires
58E8 Lowest engine speed with misfires
58E9 Water pump voltage
58EA Water pump speed
58EB Water pump speed deviation
58EC Water pump electronics temperature
58ED Water pump current
58EE Water pump reduced power
58F1 DME batch number
58F5 Input signal trim control bank 1
58F6 Input signal trim control bank 2
58F8 Tooth error learning cylinder 5
58F9 Tooth error learning cylinder 3
58FA Charcoal filter load
58FB Counter of speed increases, purge valve test
58FF Condition not known");

        //States from the SGBD tables STATE_ENG, ECU_STATE, LAMBDASTATUS, STATE_GEAR and STATE_ETC_LIH
        public static readonly Dictionary<string, string> States = new Dictionary<string, string>
        {
            { "0 ES - Motor steht", "engine off" },
            { "1 ST - Motor startet", "cranking" },
            { "2 IS - Motor im Leerlauf", "idle" },
            { "3 PL - Motor in Teillast", "part load" },
            { "4 PU - Motor im Schubbetrieb", "overrun" },
            { "5 PUC - Motor im Schubbetrieb mit Einspritzabschaltung", "overrun with fuel cut" },
            { "ES", "engine off" }, { "ST", "cranking" }, { "IS", "idle" }, { "PL", "part load" }, { "PU", "overrun" }, { "PUC", "overrun with fuel cut" },
            { "0 Motor angehalten", "engine off" },
            { "1 Motor läuft", "engine running" },
            { "2 Sychronisiert und Zündung ein", "synchronised, ignition on" },
            { "3 Sychronisiert und Zündung aus", "synchronised, ignition off" },
            { "4 Motor in Nachlauf Phase und Zündung aus", "shutting down" },
            { "5 Motor blockiert und Zündung ein", "engine blocked, ignition on" },
            { "1 Regelung AUS, Einschaltbedingung noch nicht erfuellt", "open loop, not ready yet" },
            { "2 Regelung EIN", "closed loop" },
            { "3 Regelung AUS wegen Fahrbedingung", "open loop, driving condition" },
            { "4 Regelung AUS wegen erkanntem Fehler", "open loop, fault" },
            { "5 Regelung EIN mit Einschraenkung (Sensor Fehler)", "closed loop, O2 sensor fault" },
            { "0 Neutral oder Park/Neutral", "neutral" },
            { "1. Gang", "1" }, { "2. Gang", "2" }, { "3. Gang", "3" }, { "4. Gang", "4" }, { "5. Gang", "5" }, { "6. Gang", "6" },
            { "R  Rückwärtsgang", "reverse" },
            { "0 Drosselklappe kein Notlauf", "no limp home" },
        };

        private static Dictionary<int, string> Parse(string lines)
        {
            Dictionary<int, string> table = new Dictionary<int, string>();
            foreach (string line in lines.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                table.Add(int.Parse(line.Substring(0, 4), NumberStyles.HexNumber), line.Substring(5));
            return table;
        }
    }
}
