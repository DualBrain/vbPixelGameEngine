"""A small static web server for the published browser samples.

Like any static host it serves files, plus the two things a real host would do: it sends pre-compressed .br files with
Content-Encoding: br when the browser accepts it, and it sends Cache-Control: no-store so that testing always sees the
latest build.

    python serve.py <folder> [port]
"""
import http.server, mimetypes, os, sys

class Handler(http.server.SimpleHTTPRequestHandler):
    extensions_map = {**http.server.SimpleHTTPRequestHandler.extensions_map,
                      '.wasm': 'application/wasm', '.js': 'text/javascript', '.mjs': 'text/javascript', '.dat': 'application/octet-stream'}

    def end_headers(self):
        self.send_header('Cache-Control', 'no-store')
        super().end_headers()

    def send_head(self):
        path = self.translate_path(self.path)
        accepts = 'br' in self.headers.get('Accept-Encoding', '')
        if accepts and os.path.isfile(path + '.br'):
            f = open(path + '.br', 'rb')
            self.send_response(200)
            self.send_header('Content-Type', self.guess_type(path))
            self.send_header('Content-Encoding', 'br')
            self.send_header('Content-Length', str(os.fstat(f.fileno()).st_size))
            self.end_headers()
            return f
        return super().send_head()

    def log_message(self, *args):
        pass

if __name__ == '__main__':
    folder = sys.argv[1]
    port = int(sys.argv[2]) if len(sys.argv) > 2 else 5190
    os.chdir(folder)
    print(f'Serving {folder} at http://127.0.0.1:{port}/  (Ctrl+C to stop)')
    http.server.ThreadingHTTPServer(('127.0.0.1', port), Handler).serve_forever()
