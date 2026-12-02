import React from "react";
import {Button} from "./controls";
import {trigger} from "cs2/api";
import close from "./close.svg";
import styles from "./menu.module.css";

export function ToolPanelHeader({children, label, disabled = false}: {
 children: React.ReactNode;
 label: string;
 disabled?: boolean;
}) {
 return <div className={styles.toolPanelHeader}>
  {children}
  <Button className={styles.close} disabled={disabled} aria-label={label}
   onSelect={()=>trigger("RoadStyleIntoKorea","command","exit")}>
   <img src={close} alt=""/>
  </Button>
 </div>;
}
