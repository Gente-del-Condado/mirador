"""Simula la publicación en los dos servidores, sin escribir en la red."""
import unittest
from publish import Repo, publish, test_upload as check_upload, version, GITHUB, FORGEJO, sha256

TAG, COMMIT = "v1.10.1-rc.2", "d"*40
FILES = {"Windows.zip":b"MZ", "Linux.tar.gz":b"linux", "SHA256SUMS":b"test"}


class Sim(Repo):
    def __init__(self, base):
        super().__init__(base, "prueba")
        self.release = None
        self.assets = {}
        self.commit = COMMIT
        self.fail = False

    def call(self, path, data=None, method=None, content_type=None, upload=False):
        if path.startswith(("/commits/", "/tags/")):
            return {"sha":self.commit, "commit":{"sha":self.commit}}
        if path.startswith("/releases/tags/"):
            return self.release if self.release and not self.release["draft"] else None
        if path.startswith("/releases?"):
            return [self.release] if self.release else []
        if path == "/releases":
            assert self.release is None and data["draft"]
            self.release = dict(data, id=1, html_url=self.base)
            return self.release
        if path == "/releases/1/assets":
            return list(self.assets.values())
        if path.startswith("/releases/1/assets?name="):
            if self.fail:
                raise RuntimeError("interrupción")
            name = path.split("=")[-1]
            assert name not in self.assets and upload == self.github
            if not self.github:
                assert b'name="attachment"' in data
                data = data.split(b"\r\n\r\n",1)[1].split(b"\r\n--",1)[0]
            assert data == FILES[name]
            self.assets[name] = dict(name=name, size=len(data), digest="sha256:"+sha256(data).hexdigest())
            return self.assets[name]
        assert path == "/releases/1"
        if method == "DELETE":
            assert self.release["draft"]
            self.release = None
            self.assets.clear()
            return None
        if method == "PATCH":
            assert self.assets.keys() == FILES.keys()
            self.release.update(data)
        return self.release


class Tests(unittest.TestCase):
    def setUp(self):
        self.f, self.g = Sim(FORGEJO), Sim(GITHUB)

    def deploy(self):
        publish([self.f,self.g], TAG, COMMIT, FILES)

    def test_drafts(self):
        check_upload([self.f, self.g], COMMIT, FILES)
        self.assertIsNone(self.f.release)
        self.assertIsNone(self.g.release)
        self.g.fail = True
        with self.assertRaisesRegex(RuntimeError, "interrupción"):
            check_upload([self.g], COMMIT, FILES)
        self.assertIsNone(self.g.release)

    def test_retry(self):
        self.g.fail = True
        with self.assertRaisesRegex(RuntimeError, "interrupción"):
            self.deploy()
        self.assertTrue(self.f.release["draft"] and self.g.release["draft"])
        self.g.fail = False
        self.deploy()
        self.deploy()
        for repo in [self.f,self.g]:
            self.assertFalse(repo.release["draft"])
            self.assertTrue(repo.release["prerelease"])
            self.assertEqual(repo.assets.keys(),FILES.keys())

    def test_wrong_commit(self):
        self.g.commit = "x"*40
        with self.assertRaises(RuntimeError):
            self.deploy()
        self.assertIsNone(self.f.release)

    def test_manual(self):
        self.g.release = dict(draft=False, body="Manual")
        with self.assertRaises(RuntimeError):
            self.deploy()
        self.assertIsNone(self.f.release)

    def test_version(self):
        self.assertEqual(version("v1.10"),"1.10")
        self.assertEqual(version("1.11.0"),"1.11.0")
        for tag in ("refs/heads/main", "v2;exit", "../escape", "v1.2/3", "v"):
            with self.assertRaises(ValueError):
                version(tag)


if __name__ == "__main__":
    unittest.main()
