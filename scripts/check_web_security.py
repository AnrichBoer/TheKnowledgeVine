#!/usr/bin/env python3
"""Read-only HTTP verification of the school's browser security boundary.

No sign-in, school writes, email, or server configuration changes. HTTPS fixtures
can supply their own trusted certificate rather than disabling verification.
"""
import argparse
import hashlib
import json
import ssl
from pathlib import Path
from urllib.error import HTTPError
from urllib.request import Request, build_opener, HTTPSHandler, HTTPRedirectHandler

ROOT = Path(__file__).resolve().parents[1]


class NoRedirect(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


def check(origin, browser=None, ca=None, report_only=False):
    policy = json.loads((ROOT / 'deploy/web/security-policy.json').read_text())
    csp = '; '.join(k + ' ' + ' '.join(v) for k, v in policy['directives'].items()) + ';'
    expected = {**policy['headers'], 'Content-Security-Policy-Report-Only' if report_only else 'Content-Security-Policy': csp}
    opener = build_opener(NoRedirect(), HTTPSHandler(context=ssl.create_default_context(cafile=ca)))

    def request(path, headers=None):
        try:
            response = opener.open(Request(origin + path, headers=headers or {}), timeout=15)
        except HTTPError as error:
            response = error
        with response:
            body = response.read()
            for key, value in expected.items():
                assert response.headers.get_all(key) == [value], f'{path}: missing/duplicate/wrong {key}'
            assert response.headers.get('Strict-Transport-Security') == (policy['hsts'] if origin.startswith('https://') else None), f'{path}: HTTPS-only HSTS'
            assert response.headers.get('Content-Security-Policy' if report_only else 'Content-Security-Policy-Report-Only') is None
            return response.status, response.headers, body

    deep_links = ['/home', '/about', '/contact', '/portal/login', '/portal/setup-password', '/portal/reset-password',
                  '/portal/admin/daily-notes', '/portal/admin/daily-notes/00000000-0000-0000-0000-000000000001',
                  '/portal/teacher', '/portal/parent', '/portal/admin/parent-notes', '/portal/teacher/photos', '/portal/parent/photos', '/portal/admin/photos', '/portal/admin/reports', '/portal/parent/reports']
    for path in deep_links:
        code, headers, body = request(path)
        assert code == 200, path
        if path.startswith('/portal/'):
            assert 'no-store' in headers.get('Cache-Control', ''), path
        if browser:
            assert hashlib.sha256(body).digest() == hashlib.sha256((browser / 'index.html').read_bytes()).digest(), path

    private = ['/api/portal/auth/session', '/api/portal/admin/daily-notes', '/api/portal/teacher/students',
               '/api/portal/parent/children', '/api/portal/admin/weekly-reminder', '/api/portal/parent/weekly-reminder',
               '/api/portal/teacher/parent-notes', '/api/portal/admin/parent-notes',
               '/api/portal/parent/children/00000000-0000-0000-0000-000000000001/parent-notes', '/api/portal/photos/teacher', '/api/portal/photos/parent', '/api/portal/photos/admin', '/api/portal/photos/files/00000000-0000-0000-0000-000000000001/view', '/api/portal/reports/admin', '/api/portal/reports/parent', '/api/portal/reports/files/00000000-0000-0000-0000-000000000001/view', '/api/portal/reports/files/00000000-0000-0000-0000-000000000001/download']
    for path in private:
        code, headers, _ = request(path)
        assert code == 401 and 'no-store' in headers.get('Cache-Control', ''), path
    code, csrf_headers, _ = request('/api/portal/auth/csrf')
    assert code == 200 and 'no-store' in csrf_headers.get('Cache-Control', '')
    assert request('/guides/security-check-does-not-exist.pdf')[0] == 404
    assert request('/assets/icons')[0] == 301
    etag = None
    for path, content_type in [('/ngsw-worker.js', 'javascript'), ('/ngsw.json', 'json'), ('/manifest.webmanifest', 'application/manifest+json')]:
        code, headers, _ = request(path)
        assert code == 200 and content_type in headers.get('Content-Type', ''), path
        assert 'no-cache' in headers.get('Cache-Control', ''), path
        if path.endswith('.js'):
            assert headers.get('Service-Worker-Allowed') == '/portal/'
            etag = headers.get('ETag')
    if etag:
        assert request('/ngsw-worker.js', {'If-None-Match': etag})[0] == 304
    assets = 0
    if browser:
        for file in browser.rglob('*'):
            if file.is_file():
                code, _, body = request('/' + file.relative_to(browser).as_posix())
                assert code == 200 and hashlib.sha256(body).digest() == hashlib.sha256(file.read_bytes()).digest(), file.name
                assets += 1
    return {'origin': origin, 'mode': 'report-only' if report_only else 'enforced', 'deep_links': len(deep_links),
            'private_unauthorized': len(private), 'assets': assets, 'error_redirect_and_304_headers': True,
            'hsts': policy['hsts'] if origin.startswith('https://') else 'correctly absent on HTTP'}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('origin')
    parser.add_argument('--browser-dir', type=Path)
    parser.add_argument('--ca')
    parser.add_argument('--report-only', action='store_true')
    args = parser.parse_args()
    print(json.dumps(check(args.origin.rstrip('/'), args.browser_dir, args.ca, args.report_only)))
