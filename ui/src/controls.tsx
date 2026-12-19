import React from "react";
import {Button as GameButton, FloatingButton as GameFloatingButton} from "cs2/ui";
import styles from "./controls.module.css";

// A menu update can put a second button under a stationary pointer.
const sounds = {select: "select-item"};
const theme = {button: styles.action};

export function Button(props: React.ComponentProps<typeof GameButton>) {
    return <GameButton {...props} theme={props.theme ?? theme} sounds={sounds}/>;
}

export function FloatingButton(props: React.ComponentProps<typeof GameFloatingButton>) {
    return <GameFloatingButton {...props} sounds={sounds}/>;
}

export function Tab(props: React.ComponentProps<typeof GameButton>) {
    return <Button {...props} role="tab" aria-selected={props.selected} tabIndex={props.selected ? 0 : -1}/>;
}

export function navigateTabs(event: React.KeyboardEvent<HTMLDivElement>) {
    const keys = ["ArrowLeft", "ArrowRight", "Home", "End"];
    if (!keys.includes(event.key)) return;
    const tabs = Array.from(event.currentTarget.querySelectorAll<HTMLButtonElement>('[role="tab"]:not(:disabled):not([aria-disabled="true"])'));
    const index = tabs.indexOf(event.target as HTMLButtonElement);
    if (index < 0) return;
    event.preventDefault();
    event.stopPropagation();
    const next = event.key === "Home" ? 0 : event.key === "End" ? tabs.length - 1
        : (index + (event.key === "ArrowRight" ? 1 : -1) + tabs.length) % tabs.length;
    tabs[next].focus();
    if (next !== index) tabs[next].click();
}
