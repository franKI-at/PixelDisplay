/// Schließt Lücken zwischen Speicherplätzen, damit nachfolgende Inhalte aufrücken.
public enum SlotGaps {
    /// Der nächste Umzug oder nil. `occupied` beginnt bei Platz 1, nil heißt unbekannt.
    /// Ab dem ersten unbekannten Platz bleibt alles, wie es ist: Dort könnte ein Inhalt vom iPhone liegen.
    public static func nextMove(_ occupied: [Bool?]) -> (from: Int, to: Int)? {
        let known = occupied.prefix { $0 != nil }.map { $0! }
        guard let gap = known.firstIndex(of: false), let next = known[gap...].firstIndex(of: true) else { return nil }
        return (next + 1, gap + 1)
    }
}
