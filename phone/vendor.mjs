// Maintainer-only reproducible bundle. Windows builds embed the checked-in
// result. Run from the root with node phone/vendor.mjs <isolated npm prefix>.
import { createRequire } from 'node:module'
import { readFileSync, writeFileSync } from 'node:fs'
import { resolve } from 'node:path'
const root = resolve(process.argv[2])
const local = createRequire(resolve(root,'package.json'))
const { packages } = local('./package-lock.json')
const pins = {
  '@noble/ciphers': ['2.5.0','sha512-8GB6VZwFrAex77/Mu3UBHhoTKxod8lc0yXxoGyhhyp9uXDLBVE4LoIQCJyOcQInmU7s7GcT0jqa3Vm7aTu7Xww=='],
  esbuild: ['0.28.2','sha512-HKVLS8dvII+xoKW9kmqxbRKrnWEXfJJr/FZhhJmiqIB0e053QNYFqOBouTMO/k5sID4MvCiUCvv8b9M4h32wIA==']
}
for (const [name,[version,integrity]] of Object.entries(pins)) {
  const info = packages['node_modules/'+name]
  if (info?.version !== version || info.integrity !== integrity) throw new Error('Run npm ci with the pinned version of '+name)
}
const license=readFileSync(resolve(root,'node_modules/@noble/ciphers/LICENSE'),'utf8')
const bundle=local('esbuild').buildSync({
  stdin:{contents:"import { gcm } from '@noble/ciphers/aes.js'; globalThis.AtleyraGCM = gcm",resolveDir:root},
  target:'es2020',bundle:true,write:false,minify:true,format:'iife',legalComments:'none'
})
writeFileSync(new URL('cipher.js',import.meta.url),'/*! @noble/ciphers 2.5.0 · AES-GCM\n'+license+'*/\n'+bundle.outputFiles[0].text)
