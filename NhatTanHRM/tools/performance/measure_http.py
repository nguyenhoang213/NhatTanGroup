"""Anonymous GET smoke/latency only. Bypass proxies explicitly; never send login/POST/cookies."""
import json
from pathlib import Path
import statistics
import time
import urllib.error
import urllib.request

class NoRedirect(urllib.request.HTTPRedirectHandler):
    def redirect_request(self, request, fp, code, message, headers, newurl):
        return None

opener = urllib.request.build_opener(urllib.request.ProxyHandler({}), NoRedirect())
results = []
for path, expected in [("/Account/Login", 200), ("/Account/AccessDenied", 200), ("/WorkRequests", 302), ("/MyWork", 302)]:
    samples = []
    for index in range(20):
        start = time.perf_counter()
        try:
            response = opener.open("http://localhost:5068" + path, timeout=20)
        except urllib.error.HTTPError as error:
            response = error
        header_time = time.perf_counter()
        with response:
            body = response.read()
            assert response.code == expected, (path, response.code)
        samples.append({"headerMs": (header_time-start)*1000, "totalMs": (time.perf_counter()-start)*1000, "bytes": len(body), "status": response.code})
    ordered = sorted(sample["headerMs"] for sample in samples)
    results.append({"path": path, "n": len(samples), "medianHeaderMs": statistics.median(ordered), "p95HeaderMs": ordered[18], "firstObservedHeaderMs": samples[0]["headerMs"], "bytes": samples[-1]["bytes"], "status": expected})
output = Path("artifacts/performance/http-anonymous.json")
output.write_text(json.dumps(results, indent=2), encoding="utf-8")
print(json.dumps(results, indent=2))
