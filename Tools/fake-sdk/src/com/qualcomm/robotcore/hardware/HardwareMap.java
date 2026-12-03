package com.qualcomm.robotcore.hardware;

import java.util.ArrayList;
import java.util.Iterator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import java.util.Set;
import java.util.SortedSet;
import java.util.TreeSet;

/**
 * 假 SDK 的 HardwareMap。裝置由模擬器依內建車硬體表 put 進來（docs/spec/protocol.md §5）。
 * 找不到時的例外訊息與真 SDK 相同。
 */
public class HardwareMap implements Iterable<HardwareDevice> {
    public DeviceMapping<DcMotorController> dcMotorController = new DeviceMapping<>(DcMotorController.class);
    public DeviceMapping<DcMotor> dcMotor = new DeviceMapping<>(DcMotor.class);
    public DeviceMapping<ServoController> servoController = new DeviceMapping<>(ServoController.class);
    public DeviceMapping<Servo> servo = new DeviceMapping<>(Servo.class);
    public DeviceMapping<CRServo> crservo = new DeviceMapping<>(CRServo.class);
    public DeviceMapping<ColorSensor> colorSensor = new DeviceMapping<>(ColorSensor.class);
    public DeviceMapping<VoltageSensor> voltageSensor = new DeviceMapping<>(VoltageSensor.class);
    public final List<DeviceMapping<? extends HardwareDevice>> allDeviceMappings = new ArrayList<>();

    private final Map<String, List<HardwareDevice>> allDevicesMap = new LinkedHashMap<>();

    public HardwareMap() {
        allDeviceMappings.add(dcMotorController);
        allDeviceMappings.add(dcMotor);
        allDeviceMappings.add(servoController);
        allDeviceMappings.add(servo);
        allDeviceMappings.add(crservo);
        allDeviceMappings.add(colorSensor);
        allDeviceMappings.add(voltageSensor);
    }

    @SuppressWarnings("unchecked")
    public <T> T get(Class<? extends T> classOrInterface, String deviceName) {
        T result = tryGet(classOrInterface, deviceName);
        if (result == null) {
            throw new IllegalArgumentException(String.format(
                "Unable to find a hardware device with name \"%s\" and type %s", deviceName, classOrInterface.getSimpleName()));
        }
        return result;
    }

    @SuppressWarnings("unchecked")
    public <T> T tryGet(Class<? extends T> classOrInterface, String deviceName) {
        List<HardwareDevice> list = allDevicesMap.get(deviceName.trim());
        if (list != null) {
            for (HardwareDevice d : list) if (classOrInterface.isInstance(d)) return (T) d;
        }
        return null;
    }

    public HardwareDevice get(String deviceName) {
        List<HardwareDevice> list = allDevicesMap.get(deviceName.trim());
        if (list != null && !list.isEmpty()) return list.get(0);
        throw new IllegalArgumentException("Unable to find a hardware device with name \"" + deviceName + "\"");
    }

    @SuppressWarnings("unchecked")
    public <T> List<T> getAll(Class<? extends T> classOrInterface) {
        List<T> result = new ArrayList<>();
        for (List<HardwareDevice> list : allDevicesMap.values())
            for (HardwareDevice d : list) if (classOrInterface.isInstance(d) && !result.contains(d)) result.add((T) d);
        return result;
    }

    public SortedSet<String> getAllNames(Class<? extends HardwareDevice> classOrInterface) {
        SortedSet<String> names = new TreeSet<>();
        for (Map.Entry<String, List<HardwareDevice>> e : allDevicesMap.entrySet())
            for (HardwareDevice d : e.getValue()) if (classOrInterface.isInstance(d)) names.add(e.getKey());
        return names;
    }

    public void put(String deviceName, HardwareDevice device) {
        allDevicesMap.computeIfAbsent(deviceName.trim(), k -> new ArrayList<>()).add(device);
        registerInMappings(deviceName.trim(), device);
    }

    @SuppressWarnings("unchecked")
    private void registerInMappings(String name, HardwareDevice device) {
        for (DeviceMapping<? extends HardwareDevice> m : allDeviceMappings)
            if (m.deviceTypeClass.isInstance(device)) ((DeviceMapping<HardwareDevice>) m).map.put(name, device);
    }

    public Set<String> getNamesOf(HardwareDevice device) {
        Set<String> names = new TreeSet<>();
        for (Map.Entry<String, List<HardwareDevice>> e : allDevicesMap.entrySet())
            if (e.getValue().contains(device)) names.add(e.getKey());
        return names;
    }

    public int size() {
        int n = 0;
        for (List<HardwareDevice> l : allDevicesMap.values()) n += l.size();
        return n;
    }

    @Override
    public Iterator<HardwareDevice> iterator() {
        List<HardwareDevice> all = new ArrayList<>();
        for (List<HardwareDevice> l : allDevicesMap.values()) all.addAll(l);
        return all.iterator();
    }

    public Iterable<HardwareDevice> unsafeIterable() { return this; }

    public void logDevices() {
        for (Map.Entry<String, List<HardwareDevice>> e : allDevicesMap.entrySet())
            System.err.println("HardwareMap: " + e.getKey() + " -> " + e.getValue());
    }

    /** 與真 SDK 相同的 DeviceMapping（依裝置型別的子集合）。 */
    public static class DeviceMapping<DEVICE_TYPE extends HardwareDevice> implements Iterable<DEVICE_TYPE> {
        private final Map<String, DEVICE_TYPE> map = new LinkedHashMap<>();
        private final Class<DEVICE_TYPE> deviceTypeClass;

        public DeviceMapping(Class<DEVICE_TYPE> deviceTypeClass) { this.deviceTypeClass = deviceTypeClass; }

        public DEVICE_TYPE get(String deviceName) {
            DEVICE_TYPE d = map.get(deviceName.trim());
            if (d == null) throw new IllegalArgumentException(String.format(
                "Unable to find a hardware device with name \"%s\" and type %s", deviceName, deviceTypeClass.getSimpleName()));
            return d;
        }

        public DEVICE_TYPE tryGet(String deviceName) { return map.get(deviceName.trim()); }

        public void put(String deviceName, DEVICE_TYPE device) { map.put(deviceName.trim(), device); }

        public boolean contains(String deviceName) { return map.containsKey(deviceName.trim()); }

        public boolean remove(String deviceName) { return map.remove(deviceName.trim()) != null; }

        public int size() { return map.size(); }

        public Set<Map.Entry<String, DEVICE_TYPE>> entrySet() { return map.entrySet(); }

        @Override
        public Iterator<DEVICE_TYPE> iterator() { return map.values().iterator(); }
    }
}
