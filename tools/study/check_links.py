"""
공부 노트(MyApp/Study/*.md)의 링크 검사.

  python tools/study/check_links.py

  src:경로#찾을+글자  → MyApp 프로젝트 기준 파일이 있고, 그 글자(+ = 공백, %XX 디코딩)가 파일 안에 있는지
  note:아이디        → MyApp/Study/아이디.md 가 있는지
  revisions.json 의 "studies" 가 모두 실제 노트인지, 노트가 모두 어느 버전엔가 연결됐는지
노트를 고치거나 코드를 바꾼 뒤 돌려서 깨진 링크를 찾는다.
"""
import json
import os
import re
import sys
import urllib.parse

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PROJECT = os.path.join(ROOT, "MyApp")
STUDY = os.path.join(PROJECT, "Study")

link = re.compile(r"\]\(((?:src|note):[^)\s]*)\)")
errors = 0
notes = {f[:-3] for f in os.listdir(STUDY) if f.endswith(".md")}

for name in sorted(os.listdir(STUDY)):
    if not name.endswith(".md"):
        continue
    text = open(os.path.join(STUDY, name), encoding="utf-8").read()
    for m in link.finditer(text):
        url = m.group(1)
        if url.startswith("note:"):
            if url[5:] not in notes:
                print(f"[{name}] 없는 노트: {url}")
                errors += 1
            continue
        spec = url[4:]
        path, _, anchor = spec.partition("#")
        path = urllib.parse.unquote(path)
        anchor = urllib.parse.unquote(anchor.replace("+", " "))
        full = os.path.normpath(os.path.join(PROJECT, path))
        if not os.path.isfile(full):
            print(f"[{name}] 없는 파일: {path}")
            errors += 1
            continue
        if anchor and anchor not in open(full, encoding="utf-8-sig", errors="replace").read():
            print(f"[{name}] '{anchor}' 를 {path} 에서 못 찾음")
            errors += 1

revs = json.load(open(os.path.join(PROJECT, "Assets", "revisions.json"), encoding="utf-8-sig"))
linked = set()
for r in revs:
    for s in r.get("studies", []):
        linked.add(s)
        if s not in notes:
            print(f"[revisions.json] v{r['version']} 의 없는 노트: {s}")
            errors += 1
for n in sorted(notes - linked):
    print(f"[revisions.json] 어느 버전에도 연결 안 된 노트: {n}")
    errors += 1

print(f"노트 {len(notes)}개, 문제 {errors}개")
sys.exit(1 if errors else 0)
