/** Bem mais do que 500 clientes ocupam. Acima disso, o arquivo é outro e travaria a tela. */
const maxFileSize = 2 * 1024 * 1024

/** Erro com texto pronto para mostrar ao corretor. */
export class ListFileError extends Error {}

export async function readListFile(file: File) {
  if (file.size > maxFileSize) {
    throw new ListFileError(
      'Este arquivo é grande demais. Copie até 500 linhas da planilha e cole aqui.',
    )
  }

  const text = decode(await readBytes(file))
  // Planilha do Excel, PDF e imagem têm este caractere, e texto não.
  if (text.includes('\0')) {
    throw new ListFileError(
      'Não dá para ler este tipo de arquivo. Abra a planilha, copie as linhas e cole aqui, ou salve como CSV.',
    )
  }
  return text
}

async function readBytes(file: File) {
  try {
    return await file.arrayBuffer()
  } catch {
    throw new ListFileError('Não deu para abrir o arquivo. Tente de novo ou cole as linhas aqui.')
  }
}

/** O Excel em português salva CSV em Windows-1252, que quase nunca é um UTF-8 válido. */
function decode(bytes: ArrayBuffer) {
  try {
    return new TextDecoder('utf-8', { fatal: true }).decode(bytes)
  } catch {
    return new TextDecoder('windows-1252').decode(bytes)
  }
}
