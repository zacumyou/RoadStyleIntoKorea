const path=require('path');
const deps=path.resolve(__dirname,'./node_modules');
const MiniCssExtractPlugin=require(path.join(deps,'mini-css-extract-plugin'));
module.exports={mode:'production',entry:{RoadStyleIntoKorea:'./src/index.tsx'},context:__dirname,
externalsType:'window',externals:{react:'React','cs2/modding':'cs2/modding','cs2/api':'cs2/api','cs2/ui':'cs2/ui','cs2/l10n':'cs2/l10n'},
resolve:{alias:{'ui-units':path.resolve(__dirname,'./units/ValueUnit.jsx')},extensions:['.tsx','.ts','.js'],modules:[deps]},resolveLoader:{modules:[deps]},
module:{rules:[
{test:/\.jsx$/,use:{loader:'ts-loader',options:{compiler:path.join(deps,'typescript'),transpileOnly:true,instance:'shared-units',configFile:path.join(__dirname,'tsconfig.json'),compilerOptions:{allowJs:true,jsx:'react'}}}},
{test:/\.tsx?$/,use:{loader:'ts-loader',options:{compiler: path.join(deps,'typescript')}},exclude:/node_modules/},
{test:/\.css$/,use:[MiniCssExtractPlugin.loader,{loader:'css-loader',options:{modules:{localIdentName:'rsik_[hash:base64:9]'}}}]},
{test:/\.(svg|png)$/,type:'asset/inline'}]},
output:{path:path.resolve(__dirname,'../package'),filename:'[name].mjs',library:{type:'module'},publicPath:'coui://ui-mods/'},
experiments:{outputModule:true},plugins:[new MiniCssExtractPlugin({filename:'[name].css'})]};
