import catalog from './text-catalog.json';
export type LocalText=(key:string)=>string;
type Translate=(key:string,fallback?:string)=>string|null|undefined;
// All bundled languages use game lookups; I18NEveryWhere can still override them.
export function localize(translate:Translate,ko:boolean):LocalText {
 const fallback:Record<string,string>=ko?catalog.ko:catalog.en;
 return key=>translate(key,fallback[key]||key)||fallback[key]||key;
}

export function localeAttributes(translate:Translate) {
 const lang=translate('RSIK.Menu.Language','en') || 'en';
 const dir:'rtl'|'ltr'=/^(ar|arz|ur)(-|$)/i.test(lang)?'rtl':'ltr';
 return {lang,dir,'data-rsik-locale':true};
}
