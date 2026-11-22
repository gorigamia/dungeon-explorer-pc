import {readFile,writeFile} from 'node:fs/promises';
const [source,destination]=process.argv.slice(2);
const records=JSON.parse(await readFile(source,'utf8'));let offset=0;const tracks=[];
for(const record of records){
 const fields=Object.fromEntries(record.split(/\s+/).map(field=>field.split(':')));
 const number=Number(fields.TRACK),frames=Number(fields.FRAMES),pregap=Number(fields.PREGAP??0),postgap=Number(fields.POSTGAP??0);
 if(number!==tracks.length+1||!Number.isInteger(frames)||frames<=pregap||pregap<0||postgap<0)throw new Error('Metadados de faixa inválidos.');
 const storedPregap=(fields.PGTYPE??'').startsWith('V');
 if(!storedPregap)offset+=pregap;
 tracks.push({start:offset+(storedPregap?pregap:0),data:fields.TYPE!=='AUDIO'});
 offset+=frames+postgap;
}
if(!tracks.length||tracks.length>99)throw new Error('Quantidade de faixas inválida.');
await writeFile(destination,`DECDTOC1\n${offset} ${tracks.length}\n`+tracks.map(t=>`${t.start} ${Number(t.data)}\n`).join(''));
