// Run with the system Swift toolchain. Frames on stdout, diagnostics on stderr.
import AVFoundation
import CoreVideo
import Foundation

func fail(_ reason: String) -> Never {
    FileHandle.standardError.write(Data((reason + "\n").utf8))
    exit(1)
}

let types: [AVCaptureDevice.DeviceType]
if #available(macOS 14.0, *) { types = [.builtInWideAngleCamera, .external] }
else { types = [.builtInWideAngleCamera, .externalUnknown] }
let devices = AVCaptureDevice.DiscoverySession(deviceTypes: types, mediaType: .video, position: .unspecified).devices
let allowed = devices.filter { device in
    let identity = (device.localizedName + " " + device.modelID).lowercased()
    let excluded = ["iphone","ipad","android","continuity","desk view","deskview","virtual","droidcam","epoccam","iriun","camo","phone link"]
    if excluded.contains(where: { identity.contains($0) }) { return false }
    if #available(macOS 13.0, *), device.isContinuityCamera { return false }
    return device.deviceType == .builtInWideAngleCamera || device.transportType == 0x75736220 // 'usb '
}.sorted {
    let a = $0.deviceType == .builtInWideAngleCamera, b = $1.deviceType == .builtInWideAngleCamera
    return a == b ? $0.uniqueID < $1.uniqueID : a
}
guard let index = Int(CommandLine.arguments.last ?? "0"), allowed.indices.contains(index) else {
    fail("No matching computer webcam. Connect a physical USB webcam or use the built-in camera.")
}
let device = allowed[index]
if AVCaptureDevice.authorizationStatus(for: .video) == .notDetermined {
    let done = DispatchSemaphore(value: 0)
    AVCaptureDevice.requestAccess(for: .video) { _ in done.signal() }
    done.wait()
}
guard AVCaptureDevice.authorizationStatus(for: .video) == .authorized else { fail("Allow camera access in System Settings > Privacy & Security > Camera.") }

final class Frames: NSObject, AVCaptureVideoDataOutputSampleBufferDelegate {
    func captureOutput(_ output: AVCaptureOutput, didOutput sample: CMSampleBuffer, from connection: AVCaptureConnection) {
        guard let image = CMSampleBufferGetImageBuffer(sample) else { return }
        CVPixelBufferLockBaseAddress(image, .readOnly)
        defer { CVPixelBufferUnlockBaseAddress(image, .readOnly) }
        guard let ptr = CVPixelBufferGetBaseAddress(image) else { return }
        let stride = CVPixelBufferGetBytesPerRow(image), height = CVPixelBufferGetHeight(image)
        let header = [UInt32(CVPixelBufferGetWidth(image)), UInt32(height), UInt32(stride)].map { $0.littleEndian }
        do {
            try FileHandle.standardOutput.write(contentsOf: header.withUnsafeBytes { Data($0) })
            try FileHandle.standardOutput.write(contentsOf: Data(bytesNoCopy: ptr, count: stride * height, deallocator: .none))
        } catch { exit(0) }
    }
}
let session = AVCaptureSession()
let input = try AVCaptureDeviceInput(device: device)
guard session.canAddInput(input) else { fail("The selected webcam is unavailable.") }
session.addInput(input)
for preset in [AVCaptureSession.Preset.hd1920x1080, .hd1280x720, .vga640x480, .medium] where session.canSetSessionPreset(preset) {
    session.sessionPreset = preset
    break
}
let output = AVCaptureVideoDataOutput()
output.videoSettings = [kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA]
output.alwaysDiscardsLateVideoFrames = true
let delegate = Frames()
output.setSampleBufferDelegate(delegate, queue: DispatchQueue(label: "DigiPhant.webcam.frames"))
guard session.canAddOutput(output) else { fail("Cannot start webcam video output.") }
session.addOutput(output)
let observer = NotificationCenter.default.addObserver(forName: AVCaptureDevice.wasDisconnectedNotification, object: device, queue: nil) { _ in
    fail("Computer webcam disconnected.")
}
let parent = getppid()
Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { _ in if getppid() != parent { exit(0) } }
FileHandle.standardError.write(Data(("Computer webcam: " + device.localizedName + "\n").utf8))
session.startRunning()
RunLoop.main.run()
