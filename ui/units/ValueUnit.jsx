const React = window.React;
const keepTogether = {display:"inline-block", whiteSpace:"nowrap", flexShrink:0};
const nbsp = "\u00a0";

export function quantityText(value, unit) {
    const parts = Array.isArray(value) ? value : [value];
    return parts.join(nbsp+"×"+nbsp) + (unit==="°" ? "" : nbsp) + unit;
}

export function ValueUnit({value, unit, className}) {
    return <span className={className} data-ui-quantity="" style={keepTogether}>{quantityText(value,unit)}</span>;
}

// Preserve translated word order. Only the last word and its unit stay together.
export function UnitCaption({label, unit}) {
    const text = unit ? label+" ("+unit+")" : label;
    const match = /^(.*?)(\S+)\s+(\([^()]*\))$/u.exec(text);
    if (!match) return text;
    return <>{match[1]}<span data-ui-quantity="" style={keepTogether}>{match[2]+nbsp+match[3].replace(/\s+/gu,nbsp)}</span></>;
}

export function UnitControls({children, as:Group="span", ...props}) {
    return <Group data-ui-unit-controls="" {...props}
        style={{display:"flex", flexWrap:"nowrap", minWidth:0}}>{children}</Group>;
}
/* Embedded measurements in a prop name or user-authored inspector title. */
export function InlineQuantities({text}) {
    const pattern=/(^|[^a-z0-9])([-+]?\d+(?:[.,]\d+)?)\s*(km|cm|mm|m|°|%)(?![a-z0-9])/gi;
    const parts=[];
    let offset=0, match;
    while ((match=pattern.exec(text))) {
        parts.push(text.slice(offset,match.index)+match[1],
            <ValueUnit key={match.index} value={match[2]} unit={match[3]}/>);
        offset=pattern.lastIndex;
    }
    return parts.length ? [...parts,text.slice(offset)] : text;
}
