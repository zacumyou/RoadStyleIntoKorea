import React from "react";
import styles from "./menu.module.css";

const paths: Record<string, string> = {
    "RSIK.UI.AllTools": "M3 3h8v8H3z M13 3h8v8h-8z M3 13h8v8H3z M13 13h8v8h-8z",
    "RSIK.UI.Group.0": "M7 2h10l5 20H2z M11.4 4l-.2 6h1.6l-.2-6z M11 13l-.4 7h2.8l-.4-7z",
    "RSIK.UI.Group.1": "M6 4h3L5 20H1z M11 4h3l-1 16H8z M16 4h3l4 16h-5z",
    "RSIK.UI.Group.6": "M4 22v-6c0-6 3.8-9 10-9h1V3l7 6-7 6v-4h-1c-4 0-6 1.7-6 5v6z",
    "RSIK.UI.Group.2": "M3 21l2-6h14l2 6z M10 14V9H6l6-7 6 7h-4v5z",
    "RSIK.UI.Group.3": "M2 5h8v5H2z M12 5h10v5H12z M2 12h4v6H2z M8 12h8v6H8z M18 12h4v6h-4z",
    "RSIK.UI.Group.7": "M2 6h20v4H2z M2 12h20v3h-3v6h-3v-6H8v6H5v-6H2z",
    "RSIK.UI.Group.5": "M10.8 2a1.7 1.7 0 0 1 2.4 0l7.5 7.5a1.7 1.7 0 0 1 0 2.4l-7.5 7.5a1.7 1.7 0 0 1-2.4 0l-7.5-7.5a1.7 1.7 0 0 1 0-2.4z M11 20h2v3h-2z",
    "RSIK.UI.Group.4": "M3 4h3V2h4v2h11v3H10v2H6V7H3z M3 11h11V9h4v2h3v3h-3v2h-4v-2H3z M3 18h4v-2h4v2h10v3H11v2H7v-2H3z",
};

export function CategoryIcon({ labelKey }: { labelKey: string }) {
    return <svg className={styles.categoryIcon} aria-hidden="true" focusable="false" viewBox="0 0 24 24">
        <path fill="currentColor" fillRule="evenodd" d={paths[labelKey]} />
    </svg>;
}
