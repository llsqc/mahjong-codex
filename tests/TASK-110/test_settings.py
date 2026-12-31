"""Offline structural checks. No browser or product runtime."""
from html.parser import HTMLParser
from pathlib import Path
import unittest

PAGE = (Path(__file__).resolve().parents[2] / 'reports/TASK-110/settings.html').read_text('utf-8')
OPTIONS = {
    'source': ['', 'SteamVision', 'AkagiLog'],
    'format': ['', 'east_only', 'hanchan'],
    'mode': ['deep', 'smart', 'fast'],
    'style': ['balanced', 'safe', 'high_value'],
}


class Page(HTMLParser):
    def __init__(self):
        super().__init__()
        self.nodes = {}
        self.labels = []
        self.options = {}
        self.controls = []

    def handle_starttag(self, tag, attrs):
        attrs = dict(attrs)
        if 'src' in attrs or 'href' in attrs or 'action' in attrs:
            raise ValueError('external resource')
        key = attrs.get('id')
        if key:
            if key in self.nodes:
                raise ValueError('duplicate id')
            self.nodes[key] = attrs
        if tag == 'label':
            self.labels.append(attrs['for'])
        if tag in ('select', 'input'):
            self.controls.append(key)
        if tag == 'select':
            self.current = key
            self.options[key] = []
        if tag == 'option':
            self.options[self.current].append(attrs['value'])

    def verify(self, text):
        self.feed(text)
        self.close()
        if self.options != OPTIONS:
            raise ValueError('enum')
        if self.controls != ['source', 'format', 'path', 'mode', 'style', 'timeout']:
            raise ValueError('order')
        if self.labels != self.controls:
            raise ValueError('labels')
        for key in self.controls:
            refs = self.nodes[key].get('aria-describedby', '').split()
            expected = 'effective' if key in ('mode', 'style') else key + 'Error'
            if expected not in refs or not self.nodes.keys() >= set(refs):
                raise ValueError('description')


class SettingsTests(unittest.TestCase):
    def test_contract(self):
        page = Page()
        page.verify(PAGE)
        self.assertEqual(page.nodes['notice']['role'], 'status')
        self.assertIn('当前仅启用深度 · 均衡', PAGE)
        self.assertIn('max-width:620px', PAGE)
        self.assertIn("default-src 'none'", PAGE)
        self.assertIn("form-action 'none'", PAGE)

    def test_invalid_markup(self):
        for old, new, reason in [
            ('value="hanchan"', 'value="south"', 'enum'),
            ('for="path"', 'for="source"', 'labels'),
            ('timeHelp timeoutError', 'timeHelp', 'description'),
            ('id="pathHelp"', 'id="path"', 'duplicate id'),
            ('<script>', '<script src="other.js">', 'external resource'),
        ]:
            with self.subTest(reason=reason), self.assertRaisesRegex(ValueError, reason):
                Page().verify(PAGE.replace(old, new))

    def test_actions(self):
        page = Page()
        page.verify(PAGE)
        for key in ('cancel', 'reset'):
            self.assertEqual(page.nodes[key]['type'], 'button')
        self.assertEqual(PAGE.count('type="submit"'), 1)
        self.assertNotRegex(PAGE, r'\b(fetch|XMLHttpRequest|WebSocket|localStorage|sessionStorage|indexedDB|innerHTML)\b')


if __name__ == '__main__':
    unittest.main()
