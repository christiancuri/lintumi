/** Everything about the public site that changes as lintumi is released. */

export const SITE_URL = "https://lintumi.com";

/** The public repository. */
export const SOURCE_URL = "https://github.com/christiancuri/lintumi";
export const AUTHOR_URL = "https://christiancuri.dev";

/** The notarized disk image: always the newest version. */
export const MAC_URL = `${SITE_URL}/releases/lintumi.dmg`;

/** The signed installer: always the newest version. */
export const WINDOWS_URL = `${SITE_URL}/releases/windows/lintumi-setup.exe`;

interface Release {
  stage: /** The APK on GitHub: the app is not on Google Play yet. */
    | "apk"
    /** A closed test on Google Play: `url` is the page to join it. */
    | "test"
    /** On Google Play: shows the Play badge. */
    | "released";
  url: string;
}

export const ANDROID: Release = {
  stage: "apk",
  url: `${SOURCE_URL}/releases/latest`,
};
