import Foundation
import ImageIO
import Vision

// Screen coordinates match adb input tap, with the origin at the top left.
guard CommandLine.arguments.count == 2,
      let source = CGImageSourceCreateWithURL(URL(fileURLWithPath: CommandLine.arguments[1]) as CFURL, nil),
      let image = CGImageSourceCreateImageAtIndex(source, 0, nil) else {
    exit(2)
}
let request = VNRecognizeTextRequest()
request.recognitionLevel = .accurate
request.recognitionLanguages = ["zh-Hans", "en-US"]
request.usesLanguageCorrection = false
try VNImageRequestHandler(cgImage: image).perform([request])
let rows: [[String: Any]] = (request.results ?? []).compactMap { observation in
    guard let result = observation.topCandidates(1).first else { return nil }
    let box = observation.boundingBox
    return ["text": result.string, "x": Int(box.midX * Double(image.width)),
            "y": Int((1 - box.midY) * Double(image.height))]
}
FileHandle.standardOutput.write(try JSONSerialization.data(withJSONObject: rows))
