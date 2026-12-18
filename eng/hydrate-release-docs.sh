#!/usr/bin/env bash
# Downloads every published AppSurface docs archive (a GitHub release asset named
# appsurface-docs-v<version>.tar.gz) and writes the AppSurface Docs version catalog.
#
# Usage: eng/hydrate-release-docs.sh <output-root> [source-repo]
#   <output-root>/versions.json           appsurface-docs-version-catalog-v1
#   <output-root>/releases/<version>/     exact, release-manifest-pinned trees
#
# The newest stable (non-prerelease) version becomes recommendedVersion, so /docs serves
# released docs rather than main. Prereleases stay reachable at /docs/v/<version>.
# The archives this script downloads are AppSurface documentation under AppSurface's license, not this
# repository's MIT license. See README.md#license.
set -euo pipefail

output_root="${1:?usage: hydrate-release-docs.sh <output-root> [source-repo]}"
source_repo="${2:-forge-trust/AppSurface}"

work="$(mktemp -d)"
trap 'rm -rf "${work}"' EXIT
rm -rf "${output_root}"
mkdir -p "${output_root}/releases"

tags=()
while IFS= read -r tag; do tags+=("${tag}"); done < <(gh api --paginate "repos/${source_repo}/releases" --jq '.[] | select(.draft | not) | .tag_name')
entries="${work}/catalog.jsonl"
: > "${entries}"

for tag in "${tags[@]}"; do
  version="${tag#v}"
  asset="appsurface-docs-v${version}.tar.gz"
  if ! gh release download "${tag}" --repo "${source_repo}" --pattern "${asset}" --dir "${work}/${version}" --clobber 2>/dev/null; then
    echo "::notice::${tag} has no ${asset}; skipping." >&2
    continue
  fi
  archive="${work}/${version}/${asset}"
  # Reject absolute, parent-relative, and non-regular entries before extracting anything.
  if tar -tzf "${archive}" | grep -Eq '(^/|(^|/)\.\.(/|$))'; then
    echo "${asset} contains an unsafe path entry." >&2; exit 1
  fi
  if ! tar -tzvf "${archive}" | awk '{ k = substr($1, 1, 1); if (k != "-" && k != "d") exit 1 }'; then
    echo "${asset} contains a non-regular entry." >&2; exit 1
  fi
  tree="${output_root}/releases/${version}"
  mkdir -p "${tree}"
  tar -xzf "${archive}" -C "${tree}"
  manifest="${tree}/.appsurface-docs-release-manifest.json"
  [[ -f "${manifest}" ]] || { echo "${asset} has no release manifest." >&2; exit 1; }
  sha="$(shasum -a 256 "${manifest}" | awk '{print $1}')"
  jq -nc --arg v "${version}" --arg sha "${sha}" \
    '{version:$v,label:$v,summary:("AppSurface " + $v),supportState:"Maintained",visibility:"Public",advisoryState:"None",exactTreePath:("releases/" + $v),releaseManifestSha256:$sha}' \
    >> "${entries}"
  echo "Hydrated ${version}" >&2
done

if [[ ! -s "${entries}" ]]; then
  echo "No release docs archives found in ${source_repo}." >&2
  exit 1
fi

jq -s '
  def key: (.version | capture("^(?<a>[0-9]+)\\.(?<b>[0-9]+)\\.(?<c>[0-9]+)(-(?<pre>.*))?$")
            | [(.a|tonumber), (.b|tonumber), (.c|tonumber), (if .pre == null then 1 else 0 end), (.pre // "")]);
  def stable: (.version | test("^[0-9]+\\.[0-9]+\\.[0-9]+$"));
  (sort_by(key) | reverse) as $all
  | ($all | map(select(stable)) | first | .version // null) as $rec
  | {schema:"appsurface-docs-version-catalog-v1",
     recommendedVersion:$rec,
     versions:($all | map(. + {supportState:(if .version == $rec then "Current" else "Maintained" end)}))}
' "${entries}" > "${output_root}/versions.json"

echo "Wrote ${output_root}/versions.json (recommended: $(jq -r .recommendedVersion "${output_root}/versions.json"))" >&2
