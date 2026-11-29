#!/usr/bin/env python3
"""Generate local README badges from this repository's GitHub release data."""

import html
import json
import os
import urllib.error
import urllib.request
from pathlib import Path
from typing import Any

API_ROOT = "https://api.github.com/repos"
API_VERSION = "2022-11-28"
BADGE_DIRECTORY = Path(__file__).resolve().parents[1] / "docs" / "badges"


def request_json(url: str, token: str) -> Any:
    request = urllib.request.Request(
        url,
        headers={
            "Accept": "application/vnd.github+json",
            "Authorization": f"Bearer {token}",
            "X-GitHub-Api-Version": API_VERSION,
        },
    )
    with urllib.request.urlopen(request, timeout=30) as response:
        return json.load(response)


def get_latest_release(repository: str, token: str) -> dict[str, Any] | None:
    url = f"{API_ROOT}/{repository}/releases/latest"
    try:
        release = request_json(url, token)
    except urllib.error.HTTPError as error:
        if error.code == 404:
            return None
        raise

    if not isinstance(release, dict):
        raise ValueError("GitHub returned an invalid latest-release response.")
    return release


def get_releases(repository: str, token: str) -> list[dict[str, Any]]:
    releases: list[dict[str, Any]] = []
    page_number = 1

    while True:
        url = f"{API_ROOT}/{repository}/releases?per_page=100&page={page_number}"
        page = request_json(url, token)
        if not isinstance(page, list):
            raise ValueError("GitHub returned an invalid releases response.")
        if not all(isinstance(release, dict) for release in page):
            raise ValueError("GitHub returned an invalid release entry.")

        releases.extend(page)
        if len(page) < 100:
            return releases

        page_number += 1


def count_downloads(release: dict[str, Any] | None) -> int:
    if release is None:
        return 0

    assets = release.get("assets", [])
    return sum(int(asset.get("download_count", 0) or 0) for asset in assets)


def render_badge(label: str, value: str, value_color: str) -> str:
    label_width = max(70, len(label) * 7 + 14)
    value_width = max(36, len(value) * 7 + 14)
    total_width = label_width + value_width
    accessible_label = html.escape(f"{label}: {value}", quote=True)
    safe_label = html.escape(label)
    safe_value = html.escape(value)

    return (
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{total_width}" height="28" '
        f'viewBox="0 0 {total_width} 28" role="img" aria-label="{accessible_label}">\n'
        f"  <title>{accessible_label}</title>\n"
        f'  <rect width="{total_width}" height="28" rx="3" fill="{value_color}"/>\n'
        f'  <rect width="{label_width + 2}" height="28" rx="3" fill="#2E3440"/>\n'
        f'  <rect x="{label_width}" width="2" height="28" fill="#2E3440"/>\n'
        '  <g fill="#fff" text-anchor="middle" '
        'font-family="Verdana,Geneva,DejaVu Sans,sans-serif" font-size="11">\n'
        f'    <text x="{label_width / 2}" y="18">{safe_label}</text>\n'
        f'    <text x="{label_width + value_width / 2}" y="18">{safe_value}</text>\n'
        "  </g>\n"
        "</svg>\n"
    )


def write_badges(latest_release: dict[str, Any] | None, releases: list[dict[str, Any]]) -> None:
    published_releases = [release for release in releases if not release.get("draft", False)]
    total_downloads = sum(count_downloads(release) for release in published_releases)
    latest_tag = str(latest_release["tag_name"]) if latest_release else "No release"
    latest_downloads = count_downloads(latest_release)

    badge_values = {
        "latest-release.svg": ("Latest Release", latest_tag, "#4c1"),
        "total-downloads.svg": ("Total Downloads", f"{total_downloads:,}", "#007ec6"),
        "latest-release-downloads.svg": (
            "Latest Release Downloads",
            f"{latest_downloads:,}",
            "#007ec6",
        ),
    }

    BADGE_DIRECTORY.mkdir(parents=True, exist_ok=True)
    for filename, (label, value, color) in badge_values.items():
        badge_path = BADGE_DIRECTORY / filename
        badge_path.write_text(render_badge(label, value, color), encoding="utf-8")

    print(
        f"Updated release badges: {latest_tag}, "
        f"{total_downloads:,} total downloads, {latest_downloads:,} latest-release downloads."
    )


def main() -> None:
    token = os.environ.get("GITHUB_TOKEN")
    repository = os.environ.get("GITHUB_REPOSITORY")
    if not token or not repository:
        raise RuntimeError("GITHUB_TOKEN and GITHUB_REPOSITORY must be set.")

    latest_release = get_latest_release(repository, token)
    releases = get_releases(repository, token)
    write_badges(latest_release, releases)


if __name__ == "__main__":
    main()
