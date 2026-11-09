// Keep IDs 0..32 compatible with existing saves; append three IDs per new word.
export const textIndex=(value:number)=>value<33?value%11:11+Math.floor((value-33)/3);
export const textGroup=(value:number)=>value<33?Math.floor(value/11):(value-33)%3;
export const textValue=(index:number,group:number)=>index<11?group*11+index:33+(index-11)*3+group;
