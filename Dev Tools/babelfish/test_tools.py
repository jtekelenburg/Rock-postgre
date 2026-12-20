import subprocess
from pathlib import Path
import tempfile
import unittest

from audit import scan
from convert_spatial_indexes import convert

FIXTURE = Path(__file__).with_name("spatial-index-fixture.sql").read_text()

class ConversionTests(unittest.TestCase):
    def test_audited_indexes(self):
        original = "SELECT 1;\nGO\n" + FIXTURE + "SELECT 2;\nGO\n"
        expected = ("SELECT 1;\nGO\n"
                    "CREATE SPATIAL INDEX [IX_GeoFence] ON [dbo].[Location] ([GeoFence])\nGO\n"
                    "CREATE SPATIAL INDEX [IX_GeoPoint] ON [dbo].[Location] ([GeoPoint])\nGO\n"
                    "SELECT 2;\nGO\n")
        self.assertEqual(convert(original), expected)
    def test_crlf(self):
        self.assertIn("([GeoFence])\r\nGO", convert(FIXTURE.replace("\n", "\r\n")))
    def test_partial_rejected(self):
        with self.assertRaises(ValueError):
            convert(FIXTURE.split("GO")[0] + "GO\n")
    def test_modified_rejected(self):
        with self.assertRaises(ValueError):
            convert(FIXTURE.replace("CELLS_PER_OBJECT = 16", "CELLS_PER_OBJECT = 32"))
    def test_duplicate_rejected(self):
        with self.assertRaises(ValueError):
            convert(FIXTURE * 2)

class AuditTests(unittest.TestCase):
    def test_source_inventory(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            subprocess.run(["git","init","-q",directory], check=True)
            (root/"schema.sql").write_text("CREATE SPATIAL INDEX X\nSELECT a.STIntersects(b)\n")
            (root/"app.cs").write_text("DbGeography GeoPoint;\nSqlBulkCopy loader;\n")
            (root/"web.config").write_text("MultipleActiveResultSets=true")
            (root/"ignored.sql").write_text("CREATE SPATIAL INDEX X\n")
            subprocess.run(["git","-C",directory,"add","schema.sql","app.cs","web.config"],check=True)
            report = scan(root)
            self.assertEqual(report["files_scanned"],3)
            for key in ("spatial_index","spatial_sql","ef6_spatial","bulk_copy","mars"):
                self.assertEqual(report["counts"][key],1,key)

if __name__ == "__main__":
    unittest.main()
