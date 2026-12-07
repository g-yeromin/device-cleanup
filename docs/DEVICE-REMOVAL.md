# Device checks, removal behavior and logs

## Which records are eligible?

Windows must explicitly report that a device is not present. Connected records and records with unknown presence are excluded. The app also checks manual-disable flags and problem codes; a manually disabled device or a disabled ancestor blocks removal.

Some disconnected records no longer expose a dynamic problem-code property. An explicit property/devnode-not-found result is handled separately from a read failure. Unknown configuration flags, malformed data and other read failures do not make a record eligible.

The default mode requires confirmed USB origin. Evidence can include the instance ID, enumerator, bus type, Windows location path or parent chain. This also accommodates USB storage exposed through UASP and related volume records. A class name alone is not proof of USB origin.

Other or unknown interfaces are available only after enabling **Allow other interfaces (manual selection)**. This can be useful after replacing SATA disks or PCI network cards. The interface column and confirmation identify these entries separately. Changing this mode clears the selection.

## Related devices and last-minute changes

A selected parent can have child entries. Eligible children are added to the reviewed confirmation; they are not silently removed outside that plan. A connected, manually disabled, unreadable or otherwise ineligible child blocks its parent. Cyclic relationships are blocked too.

Children are removed before their parent. Before every removal, the app takes a fresh device snapshot and checks the current state again. At the point of removal, a parent must have no remaining child records. A new child discovered after confirmation blocks the parent instead of being added automatically.

The state check and the Windows removal call are not atomic. Avoid connecting, disconnecting, enabling or disabling devices while a removal operation is running.

## The Windows operation

The backend invokes the system copy of PnPUtil with one exact instance ID:

```text
pnputil.exe /remove-device <InstanceId>
```

It does not use `/subtree`, `/force`, `/reboot` or `/delete-driver`. Driver packages remain installed. Reconnecting a device will usually allow Windows to enumerate it again, but individual preferences may reset. USB Plug and Play support does not guarantee restoration of every setting.

A successful native exit code is not sufficient: the app checks that the device record disappeared. A restart requirement is reported separately, and the app never initiates a restart. A failed child removal prevents its parent from being removed.

Windows manages registry changes associated with uninstalling the device instance. Related records, including volume history and assigned drive letters, can remain. The app does not search for or delete arbitrary registry keys.

## Reports and audit logs

Use **Logs folder** to open:

- Portable: `Data\Logs` beside `DeviceCleanup.exe`.
- Setup: `%LOCALAPPDATA%\UnpluggedDeviceCleaner\Logs`.

`scan-*.json` files contain the scan mode, device snapshot and eligibility decisions. CSV exports include identifiers, parents, classes, bus types and location paths. Field names remain stable English keys; explanations follow the selected UI language. Original device names and Windows/PnPUtil output use the language provided by Windows.

Each removal operation has a JSONL audit log with the state before each attempt, instance ID, result and PnPUtil output. If the initial audit record cannot be written, removal does not start. Enumeration or audit-write failures stop the operation; removals already completed are not rolled back.

Device identifiers can include serial numbers. Review reports before sharing them publicly.
