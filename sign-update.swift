// Unterschreibt Installationsdateien, damit die App nur echte Updates annimmt.
//   sign-update key <Schlüsseldatei>           legt den geheimen Schlüssel an, falls er fehlt, und nennt den öffentlichen
//   sign-update sign <Schlüsseldatei> <Datei>  gibt die Unterschrift aus
import CryptoKit
import Foundation

let args = CommandLine.arguments
func fail(_ s: String) -> Never { FileHandle.standardError.write(Data((s + "\n").utf8)); exit(1) }
guard args.count >= 3 else { fail("Aufruf: sign-update key|sign <Schlüsseldatei> [Datei]") }
let file = URL(fileURLWithPath: args[2])
if args[1] == "key", !FileManager.default.fileExists(atPath: file.path) {
    let secret = Curve25519.Signing.PrivateKey().rawRepresentation.base64EncodedData()
    guard FileManager.default.createFile(atPath: file.path, contents: secret, attributes: [.posixPermissions: 0o600]) else { fail("Schlüssel nicht angelegt") }
}
guard let text = try? String(contentsOf: file, encoding: .utf8), let raw = Data(base64Encoded: text.trimmingCharacters(in: .whitespacesAndNewlines)),
      let key = try? Curve25519.Signing.PrivateKey(rawRepresentation: raw) else { fail("Schlüssel nicht lesbar: \(file.path)") }
switch args[1] {
case "key": print(key.publicKey.rawRepresentation.base64EncodedString())
case "sign":
    guard args.count == 4, let data = try? Data(contentsOf: URL(fileURLWithPath: args[3])), let s = try? key.signature(for: data) else { fail("Datei nicht lesbar") }
    print(s.base64EncodedString())
default: fail("Unbekannter Befehl")
}
