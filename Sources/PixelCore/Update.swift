import CryptoKit
import Foundation

/// Eine Veröffentlichung auf GitHub, die sich als Update eignet.
public struct Release: Equatable {
    public let version: String
    public let page: URL, image: URL, signature: URL

    /// Öffentlicher Teil des Schlüssels, mit dem make-dmg.sh unterschreibt. Der geheime Teil liegt nicht im Projekt.
    public static let publicKey = "82c+8N0lGsy+ZlNo34q2aF1+cDveiXbH6teygVJwp1A="

    /// Liest die Antwort von „releases/latest“. `nil`, wenn DMG oder Unterschrift fehlen.
    public init?(json: Data) {
        struct Answer: Decodable {
            struct Asset: Decodable { let name: String, browser_download_url: URL }
            let tag_name: String, html_url: URL, draft: Bool?, prerelease: Bool?, assets: [Asset]
        }
        guard let a = try? JSONDecoder().decode(Answer.self, from: json), a.draft != true, a.prerelease != true,
              let image = a.assets.first(where: { $0.name.hasSuffix(".dmg") }),
              let signature = a.assets.first(where: { $0.name == image.name + ".sig" }) else { return nil }
        version = a.tag_name.hasPrefix("v") ? String(a.tag_name.dropFirst()) : a.tag_name
        guard Self.parts(version) != nil else { return nil }
        page = a.html_url
        self.image = image.browser_download_url
        self.signature = signature.browser_download_url
    }

    private static func parts(_ s: String) -> [Int]? {
        let p = s.split(separator: ".", omittingEmptySubsequences: false).map { Int($0) }
        return p.contains(nil) ? nil : p.compactMap { $0 }
    }
    /// Vergleicht Zahl für Zahl: 0.807 < 0.810 < 1.0. Unlesbares gilt nie als neuer.
    public static func isNewer(_ a: String, than b: String) -> Bool {
        guard var x = parts(a), var y = parts(b) else { return false }
        while x.count < y.count { x.append(0) }
        while y.count < x.count { y.append(0) }
        return y.lexicographicallyPrecedes(x)
    }
    public static func isGenuine(_ image: Data, signature: Data, key: String = publicKey) -> Bool {
        let text = String(decoding: signature, as: UTF8.self).trimmingCharacters(in: .whitespacesAndNewlines)
        guard let s = Data(base64Encoded: text), let raw = Data(base64Encoded: key),
              let k = try? Curve25519.Signing.PublicKey(rawRepresentation: raw) else { return false }
        return k.isValidSignature(s, for: image)
    }
}
