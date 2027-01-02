#!/bin/sh
# In the Wasm image, with nginx running: each kind of file of the site has the type a browser needs. A page without text/html is
# downloaded, not shown (v3.4.0), and a module without a JavaScript type does not run.
root=/usr/share/nginx/html; bad=0
for want in html:text/html css:text/css js:application/javascript mjs:application/javascript json:application/json wasm:application/wasm svg:image/svg+xml png:image/png woff2:font/woff2; do
  ext=${want%%:*}; type=${want#*:}
  file=$(find "$root" -type f -name "*.$ext" | head -1)
  [ -n "$file" ] || { echo "$ext: the site has no such file, not checked"; continue; }
  got=$(curl -sS -o /dev/null -w '%{http_code} %{content_type}' "http://127.0.0.1${file#"$root"}") || got="no answer"
  case "$got" in "200 $type"|"200 $type;"*) echo "$ext: $type" ;; *) echo "wasm-types.sh: ${file#"$root"} came as \"$got\", expected \"200 $type\" (Kmila.Wasm/deploy/nginx.conf)" >&2; bad=1 ;; esac
done
got=$(curl -sS -o /dev/null -w '%{http_code} %{content_type}' http://127.0.0.1/projects)
case "$got" in "200 text/html"*) ;; *) echo "wasm-types.sh: /projects came as \"$got\", expected the page (200 text/html)" >&2; bad=1 ;; esac
exit $bad
