"""Forward only the SePay webhook. Never log request bodies or credentials."""
import argparse
import http.client
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

parser = argparse.ArgumentParser()
parser.add_argument('--api-port', type=int, default=5184)
parser.add_argument('--proxy-port', type=int, default=5191)
args = parser.parse_args()


class Proxy(BaseHTTPRequestHandler):
    def do_POST(self):
        if self.path != '/api/v1/webhooks/sepay':
            self.send_error(404)
            return
        try:
            size = int(self.headers.get('Content-Length', '0'))
        except ValueError:
            self.send_error(400)
            return
        if not 0 < size <= 65536 or self.headers.get('Transfer-Encoding'):
            self.send_error(413)
            return
        self.connection.settimeout(35)
        body = self.rfile.read(size)
        headers = {k: v for k, v in self.headers.items()
                   if k.lower() in ('content-type', 'x-sepay-signature', 'x-sepay-timestamp')}
        connection = http.client.HTTPConnection('127.0.0.1', args.api_port, timeout=35)
        try:
            connection.request('POST', self.path, body, headers)
            response = connection.getresponse()
            result = response.read()
            self.send_response(response.status)
            self.send_header('Content-Type', 'application/json')
            self.send_header('Content-Length', str(len(result)))
            self.end_headers()
            self.wfile.write(result)
        except (OSError, http.client.HTTPException):
            self.send_error(502)
        finally:
            connection.close()

    def do_GET(self):
        self.send_error(404)

    def log_message(self, *unused):
        pass


ThreadingHTTPServer(('127.0.0.1', args.proxy_port), Proxy).serve_forever()
