window.downloadFileFromByteArray = (fileName, bytes, contentType = "application/octet-stream") => {
    let blob;
    if (typeof bytes === 'string') {
        const byteCharacters = atob(bytes);
        const byteNumbers = new Uint8Array(byteCharacters.length);
        for (let i = 0; i < byteCharacters.length; i++) {
            byteNumbers[i] = byteCharacters.charCodeAt(i);
        }
        blob = new Blob([byteNumbers], { type: contentType });
    } else if (bytes instanceof Uint8Array) {
        blob = new Blob([bytes], { type: contentType });
    } else {
        blob = new Blob([new Uint8Array(bytes)], { type: contentType });
    }

    const link = document.createElement('a');
    link.href = window.URL.createObjectURL(blob);
    link.download = fileName;
    document.body.appendChild(link);
    link.click();
    setTimeout(() => {
        document.body.removeChild(link);
        window.URL.revokeObjectURL(link.href);
    }, 200);
};
