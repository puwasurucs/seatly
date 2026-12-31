#!/usr/bin/env bash
# Tags and releases the checked-out commit if its pull request has a release label.
set -euo pipefail

stable='^v[0-9]+\.[0-9]+\.[0-9]+$'
commit=$(git rev-parse HEAD)

# Assigned first, because a failed call inside mapfile would look like a missing label.
found=$(gh api "repos/$GITHUB_REPOSITORY/commits/$commit/pulls" \
    --jq ".[] | select(.merge_commit_sha == \"$commit\") | .labels[].name | select(startswith(\"release:\"))")

if [ -z "$found" ]; then
    echo "No release label, so there is nothing to release."
    exit 0
fi

mapfile -t labels <<< "$found"

if [ "${#labels[@]}" -gt 1 ]; then
    echo "::error::Only one release label is allowed, but found: ${labels[*]}"
    exit 1
fi

# Release candidates are skipped, because they do not decide the next version.
latest=$(git tag --list 'v*' --sort=-version:refname | grep -E "$stable" | sed -n 1p)
tag=$(git tag --points-at HEAD | grep -E "$stable" || true)

# A tag can already exist here if an earlier run stopped before it published the release.
if [ -z "$tag" ]; then
    IFS=. read -r major minor patch <<< "${latest#v}"

    case "${labels[0]}" in
        release:major) tag="v$((major + 1)).0.0" ;;
        release:minor) tag="v$major.$((minor + 1)).0" ;;
        release:patch) tag="v$major.$minor.$((patch + 1))" ;;
        *) echo "::error::Unknown release label: ${labels[0]}"; exit 1 ;;
    esac

    git -c user.name="github-actions[bot]" \
        -c user.email="41898282+github-actions[bot]@users.noreply.github.com" \
        tag --annotate "$tag" --message "$tag"
    git push origin "refs/tags/$tag"
fi

if ! gh release view "$tag" > /dev/null 2>&1; then
    gh release create "$tag" --verify-tag --title "$tag" --generate-notes
fi

echo "Released $tag."
