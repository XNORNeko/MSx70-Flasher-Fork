# MSx70 Flasher Fork v1.0.5

By XNORNeko.
- A modified version/fork of Terraphantm's MSx70 Flasher (https://github.com/terraphantm/MSx70-Flasher). It uses EdiabasLib by uholeschak (https://github.com/uholeschak/ediabaslib).
Thank you so much Terraphantm and uholeschak for all of the source code, it has helped immensely in this (and the MS45 flasher) project.

!!!!ADDS FAST FLASHING OPTION, CHECKING CODES, CLEARING ADAPTATIONS, AND NO MORE FUEL PUMP ON DURING FLASHES!!!!

Supported DMEs:
- MSV70
- Potentially MSS70. I don't have one to bench flash/test in car, so please exercise caution using this flasher for those DMEs.

# Prerequisites
These carry over from the original, with some minor changes:
- Requires .NET Framework 4.5.2 or newer.

- Any INPA compatible K+DCAN cable. Please set your cable latency timer to 1ms, and NEVER flash with a cheap cable, it CAN brick your DME. If your cable has an ATmega162 chip, I recommend updating it with the EdiabasLib firmware: (https://www.sfbmwcoding.com/files/flashing_compatible_cable_ediabaslib.pdf).

- An Ediabas installation in the default folder (C:\Ediabas) with E60, E61, E63, E64, E70, E81, E87, E90 or E91 daten files.

Don't have Ediabas? Then you only need MSV70.prg (or MSS70.prg) and D_MOTOR.GRP. Put them in a folder of your choice, and in the .config file set `ecuPath` to that folder and `defaultSGBD` to `D_MOTOR.GRP`. D_MOTOR.GRP picks the right SGBD for whichever of the two is connected. To switch off the fuel pump during a flash you also need D_EKP.GRP, T_GRTB.PRG, EKPM60_2.prg, EKPM60_3.prg and EKP360.PRG in that folder. Without them flashing still works, the pump just keeps running. EdiabasLib.dll is included in the release- keep it in the same folder as the .exe.

# The Flasher Itself

I tried my best to keep the same layout as close to terraphantms MSx70 flasher, and build onto that.

**Identify and flash**

![Flash page](Reference%20Photos/v1.0.3%20Main%20Identify%20Screen.png)

**Fault codes**

![Fault Codes page](Reference%20Photos/v1.0.3%20Main%20Fault%20Code%20Readout%20Screen.png)

**Adaptations**

![Adaptations page](Reference%20Photos/v1.0.3%20Main%20Adaptation%20Screen.png)

# Changes
- Ability to swap COM ports directly in the flasher.

- Ability to read fault codes directly in the flasher, and can export them to a text file for saving (File> Save Fault Report). Clicking a fault code shows the freeze-frame data associated with it.

- Ability to clear adaptations directly in the flasher. Valvetronic and Battery change are not part of Select All, you have to tick them yourself.

- Ability to correct the safety monitor checksum of the program. If you change the program or MPC code and this checksum is wrong, and the DME keeps the throttle closed.

- Checks if the DME is still locked before anything is erased. A locked DME refuses modified files, so the flasher tells you to do the RSA bypass first.

- The RSA bypass checks that your file is an unmodified BMW program before it starts.

- Stops right away if the DME reports a failed erase or write, and tells you how to try again "safely".

- Fixed the "Security access denied" that could happen right after turning the ignition on or after a flash. The flasher now waits until the DME is ready.

- Warns if the tune or program does not match your DME.

- Warns if your cable is not set to 1ms.

- Fast Write: Skips the empty parts of the file on cars that do not use the BMW-FAST protocol, so flashing takes a little less time. It is on by default, so if you have trouble flashing, turn it off (Options> Fast Write).

- Switches off the fuel pump during a flash, so it does not drain the battery (E6x/E9x chassis with EKFP). After Flash Program the pump stays off until you flash the tune. If a flash breaks off, turn the ignition off, or wait: the pump module takes back control after 50 minutes at the latest.

- Updates DME Identify status after flashing.

# How to use it
1. Connect a battery charger. Ignition on, engine off.
2. Pick your COM port and click Identify DME.
3. Tick Full Binary and click Read DME. Keep the file, it is your backup! Do not modify the backup- it is purely there to recover the DME back to stock quickly. Make a copy of it for modifying.
4. Load the file you want to flash (for a first flash, see step 5).
5. First flash on a DME whose boot loader is still locked: load a **stock** full binary, press **Flash Program (RSA Bypass)**, then **Flash Tune**. A locked DME refuses a modified program, so the flasher does too. You only do this once.
6. Then load your modified full binary and press **Flash Program**, followed by **Flash Tune**. Never use a normal Flash Program on a locked DME.
7. If you only changed the tune, **Flash Tune** on its own is enough. This also needs the RSA bypass first: a locked DME only takes an unchanged BMW tune.

Do not start the engine between Flash Program and Flash Tune.

# Acknowledgements
Serious thanks to Terraphantm!
Without the MSx70 Flasher, none of my work on this flasher would have been possible.

# License
This application is still under The GNU General Public License v3.0. Check the LICENSE file for details.

# Disclaimer
This program is inherently invasive, and can render your DME unbootable and your car undriveable. Care must be taken when using this application. In no respect shall the authors or contributors incur any liability for any damages, including, but not limited to, direct, indirect, special, or consequential damages arising out of, resulting from, or in any way connected to the use of the application, whether or not based upon warranty, contract, tort, or otherwise; whether or not injury was sustained by persons or property or otherwise; and whether or not loss was sustained from, or arose out of, the results of, the item, or any services that may be provided by the authors and contributors.
