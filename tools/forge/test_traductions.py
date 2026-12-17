from pathlib import Path
import json,tempfile,unittest,zipfile,io
from contextlib import redirect_stdout
from unittest.mock import patch
import traduire_pack
from preparer_catalogues import SAFE

class FakeTranslator:
    def __init__(self,*args):self.memory={}
    def translate_many(self,texts):self.memory.update({text:'FR '+text for text in texts})

class Tests(unittest.TestCase):
    def setUp(self):self.temp=tempfile.TemporaryDirectory();self.root=Path(self.temp.name)
    def tearDown(self):self.temp.cleanup()
    def pack(self,name,text):
        file=self.root/name
        with zipfile.ZipFile(file,'w') as z:z.writestr(name+'.xml',text);z.writestr('trail.trl',b'BINARY-TRAIL-UNCHANGED')
        return file
    def test_memory_across_xml_names(self):
        en=self.pack('original.taco','<overlaydata><markercategory name="a" displayname="Hello"/></overlaydata>')
        fr=self.pack('fr.taco','<overlaydata><markercategory name="a" displayname="Bonjour" completion-track="true"/></overlaydata>');memory=self.root/'memory.json'
        self.assertEqual(traduire_pack.seed(en,fr,memory),2)
        with patch('traduire_pack.Translator',FakeTranslator):report=traduire_pack.translate(en,self.root/'out.taco',memory,self.root,'v1')
        self.assertTrue(report['assets_unchanged']);self.assertEqual(report['preserved'],1)
        with zipfile.ZipFile(self.root/'out.taco') as z:
            root=traduire_pack.xml(z.read('original.taco.xml'));category=root[0];self.assertEqual(category.attrib['displayname'],'Bonjour');self.assertEqual(category.attrib['completion-track'],'true');self.assertEqual(category.attrib['name'],'a');self.assertEqual(z.read('trail.trl'),b'BINARY-TRAIL-UNCHANGED')
    def test_changed_source_is_retranslated(self):
        en=self.pack('new.taco','<overlaydata><markercategory name="a" displayname="New instructions" mapid="12" xpos="34.5"/></overlaydata>');memory=self.root/'memory.json';memory.write_text(json.dumps({'category:a|displayname':{'Source':'Old instructions','French':'Anciennes consignes'}}))
        with patch('traduire_pack.Translator',FakeTranslator):traduire_pack.translate(en,self.root/'out.taco',memory,self.root,'v2')
        with zipfile.ZipFile(self.root/'out.taco') as z:
            node=traduire_pack.xml(z.read('new.taco.xml'))[0];self.assertEqual(node.attrib['displayname'],'FR New instructions');self.assertEqual(node.attrib['mapid'],'12');self.assertEqual(node.attrib['xpos'],'34.5')
    def test_dtd_is_rejected(self):
        with self.assertRaises(ValueError):traduire_pack.xml(b'<!DOCTYPE overlaydata><overlaydata/>')
    def test_ambiguous_publisher_xml_is_not_republished(self):
        en=self.pack('bad.taco','<overlaydata><markercategory name="a" mapid="1" mapid="2"/></overlaydata>')
        with patch('traduire_pack.Translator',FakeTranslator),self.assertRaises(Exception):traduire_pack.translate(en,self.root/'out.taco',self.root/'memory.json',self.root,'v3')
        self.assertFalse((self.root/'out.taco').exists())
    def test_urls_variables_and_brands_are_protected(self):
        text='Blish HUD https://example.test/path?q=2 {0} %s <b>Guild Wars 2</b>'
        self.assertEqual(SAFE.findall(text),['Blish HUD','https://example.test/path?q=2','{0}','%s','<b>','Guild Wars 2','</b>'])
    def test_blocked_translation_is_not_a_success(self):
        from actualiser import preparation_status
        summary=self.root/'summary.md'
        feed={'Releases':[{'Id':'bh.community.pathing','Version':'1.14.4'}],'Pending':[{'Id':'bh.community.pathing','Version':'1.14.5','Reason':'Patch incompatible\nTreeView.cs'}]}
        with redirect_stdout(io.StringIO()):self.assertEqual(preparation_status(feed,summary),1)
        text=summary.read_text(encoding='utf-8');self.assertIn('1.14.5',text);self.assertIn('Patch incompatible TreeView.cs',text)
        self.assertEqual(feed['Releases'][0]['Version'],'1.14.4')
    def test_ready_translation_has_success_status(self):
        from actualiser import preparation_status
        summary=self.root/'summary.md'
        self.assertEqual(preparation_status({'Releases':[{'Version':'1.14.5'}],'Pending':[]},summary),0)
        self.assertIn('adaptations bloquées : 0',summary.read_text(encoding='utf-8'))

class PathingVersions(unittest.TestCase):
    def test_curated_resources_are_staged_in_a_clean_source(self):
        from actualiser import stage_pathing_resources,PATHING_RESOURCES,ROOT
        with tempfile.TemporaryDirectory() as folder:
            source=Path(folder)
            stage_pathing_resources(source)
            self.assertEqual(set(p.name for p in source.iterdir()),set(PATHING_RESOURCES))
            for name in PATHING_RESOURCES:
                self.assertEqual((source/name).read_bytes(),(ROOT/'PathingResources'/name).read_bytes())
                self.assertIsInstance(json.loads((source/name).read_text(encoding='utf-8-sig')),dict)

    def test_missing_resource_fails_before_partial_staging(self):
        import actualiser
        with tempfile.TemporaryDirectory() as folder:
            root=Path(folder);source=root/'source';source.mkdir()
            bundle=root/'PathingResources';bundle.mkdir()
            (bundle/'CompletionDefinitions.json').write_text('{}')
            with patch.object(actualiser,'ROOT',root),self.assertRaisesRegex(ValueError,'PackLanguages.json'):
                actualiser.stage_pathing_resources(source)
            self.assertEqual(list(source.iterdir()),[])

    def test_recipe_changes_when_curated_data_changes(self):
        import actualiser
        with tempfile.TemporaryDirectory() as folder:
            root=Path(folder);(root/'PathingResources').mkdir()
            names=['pathing-fr-v2.patch','Compiler-Pathing.ps1','pathing-strings.json']
            names+=['PathingResources/'+name for name in actualiser.PATHING_RESOURCES]
            for name in names:(root/name).write_text('{}')
            with patch.object(actualiser,'ROOT',root):
                before=actualiser.pathing_recipe_hash('2.0.3')
                (root/'PathingResources/PackText.fr.json').write_text('{"new":"Nouveau"}')
                self.assertNotEqual(before,actualiser.pathing_recipe_hash('2.0.3'))

    def test_patch_for_each_supported_major(self):
        from actualiser import pathing_patch
        self.assertEqual(pathing_patch('1.14.5').name,'pathing-fr.patch')
        self.assertEqual(pathing_patch('2.0.2').name,'pathing-fr-v2.patch')
        self.assertTrue(pathing_patch('2.0.2').is_file())
    def test_unsupported_major_is_not_silently_reused(self):
        from actualiser import pathing_patch
        for version in ['3.0.0','invalid']:
            with self.assertRaises(ValueError):pathing_patch(version)

if __name__=='__main__':unittest.main()
