from pathlib import Path
import unittest
from xml.etree import ElementTree as ET

ROOT = Path(__file__).resolve().parents[2] / "dotnet"


class ProjectLayout(unittest.TestCase):
    def test_solution(self):
        files = {ROOT / item.attrib["Path"] for item in ET.parse(ROOT / "MahjongCodex.slnx").iter("Project")}
        expected = set(ROOT.glob("src/*/*.csproj")) | set(ROOT.glob("tests/*/*.csproj"))
        self.assertEqual(expected, files)
        self.assertEqual(32, len(files))
        for project in files:
            self.assertTrue(project.with_name("packages.lock.json").is_file())
            if project.parent.parent.name == "src":
                test = project.stem + ".Tests"
                self.assertIn(ROOT / "tests" / test / (test + ".csproj"), files)

    def test_boundaries(self):
        graph = {}
        for path in ROOT.glob("src/*/*.csproj"):
            xml = ET.parse(path)
            refs = {node.attrib["Include"].split("/")[-1][:-7] for node in xml.iter("ProjectReference")}
            graph[path.stem] = refs
            self.assertNotIn("Parity", refs)
            if path.stem not in {"App", "Desktop", "Vision"}:
                self.assertIsNone(xml.find(".//UseWPF"))
                self.assertIsNone(xml.find(".//TargetFramework"))

        def closure(name, stack):
            self.assertNotIn(name, stack)
            return {name}.union(*(closure(ref, stack + [name]) for ref in graph[name]))

        for name in graph:
            deps = closure(name, [])
            if name in {"Domain", "Tiles", "Strategy", "Scoring", "GameState", "Decision"}:
                self.assertFalse(deps & {"App", "Vision", "Desktop", "Codex", "Akagi", "WebFlow", "WebStream"})
        self.assertEqual(set(), graph["Domain"])
