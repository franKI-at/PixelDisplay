#!/usr/bin/env python3
"""Prüft, ob jeder Text der Windows-App in allen Sprachen übersetzt ist."""
import re, sys, glob, os
os.chdir(os.path.dirname(os.path.abspath(__file__)))
lit = r'"((?:[^"\\]|\\.)*)"'
used = set()
for f in glob.glob("App/*.cs"):
    s = open(f, encoding="utf-8").read()
    used |= set(re.findall(r'\bTr\(' + lit, s)) | set(re.findall(r'\? Tr\(' + lit, s)) | set(re.findall(r'(?:\.|\b)Send\(' + lit, s)) | set(re.findall(r'Ready\?\.Invoke\((?:on \? null : )?' + lit, s))
    used |= set(re.findall(r'=> Text\(' + lit, s)) | set(re.findall(r'\((?:Tool|CustomCountdown\.Symbol)\.\w+, ' + lit, s)) | set(re.findall(r'\(' + lit + r', "\w+", \(\) => new \w+Page', s))
    used |= set(re.findall(r'Detail \{[^}]*\} = ' + lit, s)) | set(re.findall(r'\? "(\w+)" : "(\w+)", f\.Length', s) and ["Animation", "Bild"])
def table(p): return dict(re.findall(r'^' + lit + r'\s*=\s*' + lit + ';', open(p, encoding="utf-8").read(), re.M)) if os.path.exists(p) else {}
bad = 0
for l in ["en", "es", "fr", "it", "pt"]:
    main, own = table(f"../Resources/{l}.lproj/Localizable.strings"), table(f"App/Strings/{l}.strings")
    for k in sorted(used - set(main) - set(own)): print(f"{l} fehlt: {k}"); bad += 1
    for k in sorted(set(own) - used): print(f"{l} unbenutzt: {k}"); bad += 1
    for k, v in own.items():
        if set(re.findall(r"\{\d\}", k)) != set(re.findall(r"\{\d\}", v)): print(f"{l} Platzhalter: {k}"); bad += 1
print("ok, %d Texte in 5 Übersetzungen" % len(used) if not bad else f"{bad} Fehler"); sys.exit(bool(bad))
